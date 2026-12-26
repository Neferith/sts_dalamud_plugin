using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;

namespace SceneLog.Domain.Reading;

/// <summary>Résultat de l'application d'un chargement.</summary>
public enum LoadApply
{
    /// <summary>Données appliquées, recalcul demandé.</summary>
    Applied,
    /// <summary>Rafraîchissement sans nouvelle entrée : rien réappliqué.</summary>
    NothingNew,
    /// <summary>Chargement périmé (version dépassée ou autre scène) : jeté.</summary>
    Stale,
}

/// <summary>Ticket d'un chargement en vol.</summary>
public sealed record LoadTicket(
    int Version,
    int ModVersionAtStart,
    bool IsIncremental,
    long Offset,
    IReadOnlyList<SceneEntry> KnownEntries,
    int KnownIgnored,
    int MaxAppliedId);

/// <summary>Demande de recalcul (Clean + BuildRows) à exécuter en arrière-plan.</summary>
public sealed record RecalcRequest(int Version, Guid SceneId, Scene Scene, IReadOnlyList<SceneEntry> Entries);

/// <summary>
/// Orchestre la vue lecture sans Dalamud ni ImGui, avec des appels sur le fil du jeu.
/// Sépare chargements et modifications par versions : seul le dernier recalcul est affiché
/// et un chargement ne remplace pas une scène modifiée depuis son départ.
/// </summary>
public sealed class SceneViewCoordinator
{
    private int _loadVersion;
    private int _modVersion;
    private int _recalcVersion;

    /// <summary>Scène affichée.</summary>
    public Guid? SceneId { get; private set; }

    /// <summary>Version des chargements (pour garder les erreurs périmées).</summary>
    public int LoadVersion => _loadVersion;

    /// <summary>Version des modifications (pour garder les erreurs périmées).</summary>
    public int ModificationVersion => _modVersion;

    /// <summary>Version des recalculs (pour garder les erreurs périmées).</summary>
    public int RecalcVersion => _recalcVersion;

    /// <summary>Entrées fusionnées (disque + file), dans l'ordre des Id.</summary>
    public IReadOnlyList<SceneEntry> Entries { get; private set; } = [];

    /// <summary>Version des entrées (recalcul des listes dérivées, ex. canaux présents).</summary>
    public int EntriesVersion { get; private set; }

    /// <summary>Offset de lecture incrémentale du journal.</summary>
    public long Offset { get; private set; }

    /// <summary>Nombre de lignes illisibles cumulé.</summary>
    public int IgnoredLines { get; private set; }

    /// <summary>Plus grand Id d'entrée appliqué.</summary>
    public int MaxAppliedId { get; private set; }

    /// <summary>Métadonnées de la scène affichée.</summary>
    public Scene? Scene { get; private set; }

    /// <summary>Lignes affichées (dernier recalcul appliqué).</summary>
    public IReadOnlyList<SceneDisplayRow> Rows { get; private set; } = [];

    /// <summary>Version des lignes (cache des hauteurs, filtre).</summary>
    public int RowsVersion { get; private set; }

    /// <summary>
    /// Demande de suivi du bas consommée seulement par le recalcul appliqué.
    /// Un recalcul périmé conserve la demande pour le prochain recalcul appliqué.
    /// </summary>
    public bool FollowBottomRequested { get; private set; }

    /// <summary>Mémorise que le suivi du bas est demandé (au chargement appliqué).</summary>
    public void RequestFollowBottom() => FollowBottomRequested = true;

    /// <summary>Change de scène : réinitialise l'état et invalide tout ce qui est en vol.</summary>
    public void OpenScene(Guid sceneId)
    {
        SceneId = sceneId;
        Entries = [];
        EntriesVersion++;
        Offset = 0;
        IgnoredLines = 0;
        MaxAppliedId = 0;
        Scene = null;
        Rows = [];
        RowsVersion++;
        FollowBottomRequested = false;
        _loadVersion++;
        _modVersion++;
        _recalcVersion++;
    }

    /// <summary>Begin d'un chargement. Capture l'état incrémental et la version des modifications.</summary>
    public LoadTicket BeginLoad(bool incremental)
    {
        _loadVersion++;
        return new LoadTicket(
            Version: _loadVersion,
            ModVersionAtStart: _modVersion,
            IsIncremental: incremental,
            Offset: incremental ? Offset : 0,
            KnownEntries: incremental ? Entries.ToList() : [],
            KnownIgnored: incremental ? IgnoredLines : 0,
            MaxAppliedId: incremental ? MaxAppliedId : 0);
    }

    /// <summary>
    /// Applique les entrées, l'offset et les lignes illisibles, puis demande un recalcul.
    /// Ne remplace pas la scène si une modification a été lancée ou terminée depuis le
    /// début du chargement.
    /// </summary>
    public LoadApply TryCompleteLoad(LoadTicket ticket, Guid sceneId, SceneEntriesPage page,
        IReadOnlyList<SceneEntry> pending, Scene scene, out RecalcRequest? recalc)
    {
        recalc = null;
        if (ticket.Version != _loadVersion || sceneId != SceneId)
            return LoadApply.Stale;

        var diskAll = SceneReading.MergeEntries(ticket.KnownEntries, page.Entries);
        var merged = SceneReading.MergeEntries(diskAll, pending);

        if (ticket.IsIncremental && page.Entries.Count == 0 && !pending.Any(e => e.Id > ticket.MaxAppliedId))
            return LoadApply.NothingNew;

        Entries = merged;
        EntriesVersion++;
        Offset = page.NextOffset;
        IgnoredLines = ticket.KnownIgnored + page.IgnoredLines;
        MaxAppliedId = merged.Count > 0 ? merged.Max(e => e.Id) : ticket.MaxAppliedId;

        if (ticket.ModVersionAtStart == _modVersion)
            Scene = scene;

        recalc = BeginRecalc();
        return LoadApply.Applied;
    }

    /// <summary>Begin d'une modification (incrémente la version des modifications).</summary>
    public int BeginModification()
    {
        _modVersion++;
        return _modVersion;
    }

    /// <summary>
    /// Applique la dernière modification et demande un recalcul. Incrémente la version
    /// pour empêcher les chargements plus anciens de remplacer la scène.
    /// </summary>
    public bool TryCompleteModification(int modVersion, Guid sceneId, Scene updated, out RecalcRequest? recalc)
    {
        recalc = null;
        if (modVersion != _modVersion || sceneId != SceneId)
            return false;

        Scene = updated;
        _modVersion++;
        recalc = BeginRecalc();
        return true;
    }

    /// <summary>Demande un recalcul sur l'état courant. Null si aucune scène.</summary>
    public RecalcRequest? BeginRecalc()
    {
        if (Scene is null || SceneId is null)
            return null;
        _recalcVersion++;
        return new RecalcRequest(_recalcVersion, SceneId.Value, Scene, Entries);
    }

    /// <summary>
    /// N'applique que le dernier recalcul pour la scène courante et consomme alors la
    /// demande de suivi du bas. Un recalcul périmé conserve cette demande.
    /// </summary>
    public bool TryCompleteRecalc(RecalcRequest request, IReadOnlyList<SceneDisplayRow> rows, out bool followBottom)
    {
        followBottom = false;
        if (request.Version != _recalcVersion || request.SceneId != SceneId)
            return false;

        Rows = rows;
        RowsVersion++;
        followBottom = FollowBottomRequested;
        FollowBottomRequested = false;
        return true;
    }
}
