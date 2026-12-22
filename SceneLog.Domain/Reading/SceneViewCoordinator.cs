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
/// Orchestration pure de la vue lecture (lots 6.1/6.2), sans Dalamud ni ImGui.
/// Sépare chargements et modifications pour qu'ils ne s'annulent plus :
/// un chargement met à jour les entrées, l'offset et les lignes illisibles ; une
/// modification met à jour la scène ; chacun demande ensuite un recalcul (Clean +
/// BuildRows) avec SON numéro de version — seul le dernier recalcul est affiché.
/// Un chargement ne remplace pas la scène si une modification a été lancée ou terminée
/// depuis son départ. Tous les appels se font sur le fil du jeu (pas de verrou).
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
    /// Demande de suivi du bas en attente. Posée au chargement (lot 6.2 retouche),
    /// consommée SEULEMENT par le recalcul réellement appliqué : les nouvelles lignes
    /// n'arrivent qu'au recalcul, au moins une image après le chargement.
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
    /// Applique un chargement terminé. Les entrées, l'offset et les illisibles sont
    /// toujours appliqués (même si une modification est intervenue) ; la scène n'est
    /// PAS remplacée si une modification a été lancée ou terminée depuis le départ
    /// du chargement. Demande un recalcul si quelque chose a été appliqué.
    /// </summary>
    public LoadApply TryCompleteLoad(LoadTicket ticket, Guid sceneId, SceneEntriesPage page,
        IReadOnlyList<SceneEntry> pending, Scene scene, out RecalcRequest? recalc)
    {
        recalc = null;
        if (ticket.Version != _loadVersion || sceneId != SceneId)
            return LoadApply.Stale;

        var diskAll = SceneReading.MergeEntries(ticket.KnownEntries, page.Entries);
        var merged = SceneReading.MergeEntries(diskAll, pending);

        // Rafraîchissement incrémental sans aucune nouvelle entrée : rien réappliquer.
        if (ticket.IsIncremental && page.Entries.Count == 0 && !pending.Any(e => e.Id > ticket.MaxAppliedId))
            return LoadApply.NothingNew;

        Entries = merged;
        EntriesVersion++;
        Offset = page.NextOffset;
        IgnoredLines = ticket.KnownIgnored + page.IgnoredLines;
        MaxAppliedId = merged.Count > 0 ? merged.Max(e => e.Id) : ticket.MaxAppliedId;

        // Ne pas remplacer la scène si une modification a été lancée ou terminée
        // depuis le départ de ce chargement.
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
    /// Applique une modification terminée (si c'est la dernière) et demande un recalcul.
    /// Incrémente la version des modifications : les chargements partis avant ne
    /// remplaceront plus la scène.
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
    /// N'Applique que le DERNIER recalcul demandé, pour la scène courante.
    /// En cas de succès, consomme la demande de suivi du bas éventuelle :
    /// <paramref name="followBottom"/> vaut vrai si le défilement doit suivre.
    /// Un recalcul périmé (remplacé par celui d'une modification, autre scène)
    /// ne consomme PAS la demande : elle est conservée pour le recalcul qui
    /// sera réellement appliqué.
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
