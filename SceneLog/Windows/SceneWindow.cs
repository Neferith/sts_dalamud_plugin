using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Resources;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace SceneLog.Windows;

/// <summary>
/// Vue lecture d'une scène (lots 6.1, 6.2 et refonte 8.3). Lecture seule sur le journal
/// (entries.jsonl jamais modifié) ; les modifications (choix manuels, personnes masquées,
/// alias, canaux masqués, options de nettoyage) passent par UpdateSceneReadingUseCase,
/// une par une. Une seule instance qui change de scène.
/// L'orchestration (chargements / modifications / recalculs qui ne s'annulent plus) est
/// dans <see cref="SceneViewCoordinator"/>, classe pure testée sans Dalamud ni ImGui :
/// un chargement met à jour les entrées, une modification met à jour la scène, et chacun
/// demande un recalcul (Clean + BuildRows) avec SON numéro de version — seul le dernier
/// est affiché. Clean + BuildRows tournent en ARRIÈRE-PLAN ; seule l'affectation passe
/// par RunOnTick. Scène en cours : rafraîchissement ≤ 1/s par lecture incrémentale ;
/// métadonnées = copie mémoire SEULEMENT si la scène est active, sinon flush puis disque.
/// Liste virtualisée, hauteurs en cache. Clic droit sur une ligne : menu contextuel qui
/// garde les Ids et la scène du clic.
/// Refonte 8.3 : en-tête (titre, sous-titre, recherche, Options, Exporter), lignes à
/// gauche, panneau d'options à droite (290 px, fond #1B1B1E, défilant, ouvert par
/// défaut). Thème commun UiTheme/UiColors comme MainWindow (Push/Pop, marges 16 x 12
/// en PreDraw/PostDraw, BgAlpha 0.97, fond #131315). Texte des lignes partagé avec
/// l'export via <see cref="LineTextPreparer"/> et <see cref="SceneRowText"/> ; couleurs
/// des personnes via <see cref="SpeakerColors"/>. Les popups sont ouverte AU NIVEAU DE
/// LA FENÊTRE : elles s'affichent même quand la liste devient vide.
/// NE PAS TOUCHER (règle du lot) : SceneViewCoordinator, chargement, recalcul,
/// suivi du bas, UpdateSceneReadingUseCase.
/// </summary>
public sealed class SceneWindow : Window
{
    private static readonly Vector4 ColError = UiColors.Error;
    private static readonly Vector4 ColHidden = new(0.55f, 0.55f, 0.55f, 1f);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);

    private readonly Plugin _plugin;

    // Orchestration pure (état des données : entrées, scène, lignes, versions).
    private readonly SceneViewCoordinator _coordinator = new();

    private Guid? _sceneId;
    private string _sceneTitle = "";
    private bool _isCurrentScene;

    // Chargement (le coordinateur porte les versions et les données)
    private bool _loading;
    private bool _recalcInProgress;
    private string? _loadError;
    private string? _modError;
    private DateTime _lastRefreshUtc = DateTime.MinValue;
    private bool _scrollToBottom;
    private bool _firstScroll;
    private bool _finalRefreshPending;

    // Modifications (lot 6.2)
    private int _modificationsInProgress;

    // Filtre (recherche + bascule masquées), mis en cache sur la version des lignes
    private string _searchQuery = "";
    private bool _showHidden;
    private List<SceneDisplayRow> _filteredRows = [];
    private int _rowsVersion;
    private int _filterRowsVersion = -1;
    private string? _filterQuery;
    private bool _filterShowHidden;

    // Panneau d'options (lot 8.3) : ouvert par défaut, bascule par le bouton « Options ».
    private bool _optionsOpen = true;

    // Menu contextuel : garde les Ids et la scène DU CLIC
    private bool _menuOpen;
    private bool _menuRequested;
    private string _menuPopupId = "";
    private Guid _menuSceneId;
    private IReadOnlyList<int> _menuSourceIds = [];
    private bool _menuIsHidden;
    private bool _menuHasManual;
    private string? _menuSpeakerKey;
    private bool _menuSpeakerExcluded;
    private int _menuPositionId = -1;
    private string _menuDisplayName = "";

    // Renommage (alias) : le clic pose un drapeau, OpenPopup est appelé au niveau
    // de la fenêtre (même niveau que BeginPopupModal), pas dans le menu.
    private bool _renameOpen;
    private bool _renameRequested;
    private bool _renameFocusPending;
    private const string RenamePopupId = "##rename_alias";
    private string? _renameSpeakerKey;
    private string _renameSpeakerName = "";
    private string? _renameSpeakerWorld;
    private string _renameDisplayName = "";
    private string _renameDraft = "";

    // Brouillons d'alias du panneau (sauvegarde à la validation, pas à chaque lettre)
    private readonly Dictionary<string, string> _aliasDrafts = new();
    private string? _aliasCancelKey;

    // Canaux présents dans la scène : recalculés quand les entrées changent
    private List<SceneChannel> _presentChannels = [];
    private int _channelsVersion = -1;

    // Remplaceur d'alias partagé avec l'export, recréé quand les lignes changent
    private AliasReplacer? _replacer;
    private int _replacerVersion = -1;

    // Cache des mises en page (liste virtualisée) : la hauteur suit EXACTEMENT le dessin.
    private readonly Dictionary<int, RowLayout> _layoutCache = new();
    private float _cacheWidth = -1;
    private float _cacheFont = -1;
    private int _cacheRowsVersion = -1;
    private float _totalHeight;

    /// <summary>Mise en page d'une ligne, calculée une fois et partagée mesure/dessin.</summary>
    private sealed record RowLayout(
        RowDisplayText? Display,
        string? ReasonLabel,
        float TextWidth,
        float Height,
        bool IsSeparator,
        string SeparatorText);

    /// <summary>Initialise une nouvelle instance de la vue lecture.</summary>
    public SceneWindow(Plugin plugin)
        : base(Strings.SceneReaderTitle)
    {
        _plugin = plugin;
        // Pas de facteur GlobalScale ici : Window l'applique déjà (WindowHost.cs).
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(620, 420),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(980, 660);
        SizeCondition = ImGuiCond.FirstUseEver;
        BgAlpha = 0.97f;
    }

    /// <inheritdoc/>
    /// <remarks>Marges 16 x 12 (à l'échelle), comme MainWindow : poussées AVANT Draw.</remarks>
    public override void PreDraw()
    {
        base.PreDraw();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 12) * ImGuiHelpers.GlobalScale);
    }

    /// <inheritdoc/>
    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        base.PostDraw();
    }

    /// <summary>Ouvre la vue sur une scène. Une seule fenêtre, qui change de scène.</summary>
    public void OpenScene(Guid sceneId, string title)
    {
        _sceneId = sceneId;
        _sceneTitle = title;
        _isCurrentScene = _plugin.Recorder.ActiveSceneId == sceneId;
        _coordinator.OpenScene(sceneId);
        _filteredRows = [];
        _loadError = null;
        _modError = null;
        _loading = false;
        _recalcInProgress = false;
        _searchQuery = "";
        _showHidden = false;
        _optionsOpen = true;
        _menuOpen = false;
        _menuRequested = false;
        _menuPositionId = -1;
        _renameOpen = false;
        _renameRequested = false;
        _aliasDrafts.Clear();
        _aliasCancelKey = null;
        _replacer = null;
        _replacerVersion = -1;
        _rowsVersion++;
        _filterRowsVersion = -1;
        _layoutCache.Clear();
        _cacheRowsVersion = -1;
        _channelsVersion = -1;
        _lastRefreshUtc = DateTime.UtcNow; // l'intervalle d'1 s court dès l'ouverture
        _firstScroll = _isCurrentScene;   // première ouverture de la scène en cours : toujours en bas
        _finalRefreshPending = false;
        IsOpen = true;
        StartLoad(incremental: false, followBottom: _isCurrentScene);
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        if (_sceneId is not { } sceneId)
            return;

        // Thème commun (comme MainWindow) + fond de lecture #131315.
        UiTheme.Push();
        ImGui.PushStyleColor(ImGuiCol.WindowBg, UiColors.ReaderBackground);
        try
        {
            DrawContent(sceneId);
        }
        finally
        {
            ImGui.PopStyleColor();
            UiTheme.Pop();
        }
    }

    private void DrawContent(Guid sceneId)
    {
        // Fin de scène : la scène affichée cesse d'être en cours → dernier rafraîchissement
        // (différé si un chargement est déjà lancé, voir plus bas).
        var isCurrentNow = _plugin.Recorder.ActiveSceneId == sceneId;
        if (_isCurrentScene && !isCurrentNow)
            _finalRefreshPending = true;
        _isCurrentScene = isCurrentNow;

        DrawHeader(sceneId);

        // Erreurs et lignes illisibles, seulement si besoin.
        if (_coordinator.IgnoredLines > 0)
            ImGui.TextUnformatted(string.Format(Strings.IgnoredLinesLabel, _coordinator.IgnoredLines));
        if (_loadError is not null)
            ImGui.TextColored(ColError, _loadError);
        if (_modError is not null)
            ImGui.TextColored(ColError, _modError);

        // Rafraîchissement final de fin de scène (au passage : suit le bas si le joueur
        // y était), après la fin du chargement en cours s'il y en a un ; sinon
        // rafraîchissement périodique de la scène en cours (≤ 1/s).
        if (_finalRefreshPending && !_loading)
        {
            _finalRefreshPending = false;
            _lastRefreshUtc = DateTime.UtcNow;
            StartLoad(incremental: true, followBottom: true);
        }
        else if (_isCurrentScene && !_loading && DateTime.UtcNow - _lastRefreshUtc >= RefreshInterval)
        {
            _lastRefreshUtc = DateTime.UtcNow;
            StartLoad(incremental: true, followBottom: true);
        }

        // Deux zones : les lignes à gauche, le panneau d'options à droite (290 px).
        var s = ImGuiHelpers.GlobalScale;
        var avail = ImGui.GetContentRegionAvail();
        var gap = 8f * s;
        var panelWidth = _optionsOpen ? 290f * s : 0f;
        DrawRowsZone(avail.X - panelWidth - (_optionsOpen ? gap : 0f), avail.Y);
        if (_optionsOpen)
        {
            ImGui.SameLine(0f, gap);
            DrawOptionsPanel(avail.Y);
        }

        // Popups AU NIVEAU DE LA FENÊTRE : affichés même si la liste devient vide.
        OpenPendingRowMenu();
        DrawRowMenu();
        DrawRenamePopup();
    }

    // ---------------------------------------------------------------- En-tête (lot 8.3)

    private void DrawHeader(Guid sceneId)
    {
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        // Contrôles à droite : recherche 230 px, « Options », « Exporter » rouge principal.
        var searchWidth = 230f * s;
        var controlsWidth = searchWidth + style.ItemSpacing.X
            + UiTheme.MeasureButtonsWidth(Strings.OptionsButton) + style.ItemSpacing.X
            + UiTheme.MeasureButtonsWidth(Strings.ExportButton);

        // Titre en blanc (tronqué si trop long), alias appliqués comme à l'export.
        // Point rouge si la scène est active.
        var availWidth = ImGui.GetContentRegionAvail().X;
        var titleWidth = Math.Max(0f, availWidth - controlsWidth - style.ItemSpacing.X);
        var replacer = Replacer();
        var rawTitle = _coordinator.Scene?.Title ?? _sceneTitle;
        var title = MainWindowModel.FitText(replacer.Apply(rawTitle, null), titleWidth, t => ImGui.CalcTextSize(t).X);
        if (_isCurrentScene)
        {
            UiTheme.DrawDot(UiColors.RecordingDot, s);
            ImGui.SameLine();
        }
        ImGui.TextColored(UiColors.CellTitleText, title);

        UiTheme.AlignRight(controlsWidth);
        ImGui.SetNextItemWidth(searchWidth);
        ImGui.InputTextWithHint("##reader_search", Strings.ReaderSearchHint, ref _searchQuery, 100);
        ImGui.SameLine();
        if (_optionsOpen)
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.SourceActiveBackground);
        if (ImGui.Button(Strings.OptionsButton))
            _optionsOpen = !_optionsOpen;
        if (_optionsOpen)
            ImGui.PopStyleColor();
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
        if (ImGui.Button(Strings.ExportButton))
            _plugin.OpenSceneExport(sceneId, _sceneTitle);
        ImGui.PopStyleColor(3);

        // Sous-titre #B9B9C2 : date, lieu (alias appliqués), nombre de lignes ;
        // « (en cours) » si active.
        var parts = new List<string>();
        if (_coordinator.Scene is { } scene)
        {
            var local = TimeZoneInfo.ConvertTime(scene.StartedAt, TimeZoneInfo.Local);
            parts.Add(local.ToString("dd/MM/yyyy"));
            if (!string.IsNullOrWhiteSpace(scene.Place))
                parts.Add(replacer.Apply(scene.Place, null));
            parts.Add(MainWindowModel.CountLabel(scene.EntryCount, Strings.LineSingular, Strings.LinePlural));
        }
        var subtitle = string.Join(", ", parts);
        if (_isCurrentScene)
            subtitle = subtitle.Length > 0 ? $"{subtitle} {Strings.CurrentSceneTag}" : Strings.CurrentSceneTag;
        ImGui.TextColored(UiColors.LabelText, subtitle);
    }

    // ---------------------------------------------------------------- Chargement arrière-plan

    /// <summary>
    /// Lance un chargement en arrière-plan. En incrémental (rafraîchissement), part de
    /// l'offset et des entrées déjà lues (capturés par le ticket du coordinateur) ;
    /// sinon relit tout (ouverture de la vue). La lecture (file avant disque,
    /// métadonnées mémoire si active sinon flush puis disque) est PARTAGÉE avec
    /// l'export via <see cref="ISceneReader"/>. L'application passe par le
    /// coordinateur : les entrées sont toujours appliquées, la scène ne remplace pas
    /// celle d'une modification intervenue depuis le départ du chargement.
    /// </summary>
    private void StartLoad(bool incremental, bool followBottom)
    {
        var sceneId = _sceneId!.Value;
        var ticket = _coordinator.BeginLoad(incremental);
        _loading = true;
        if (!incremental)
            _loadError = null;

        _ = Task.Run(async () =>
        {
            try
            {
                // Lecture PARTAGÉE avec l'export (lot 7.2) : PeekPending AVANT le
                // disque, métadonnées mémoire seulement si la scène est active,
                // sinon flush puis disque.
                var read = await _plugin.SceneReader.ReadAsync(sceneId, ticket.Offset);
                var pending = read.Pending;
                var page = read.Page;
                var scene = read.Scene;

                _ = Plugin.Framework.RunOnTick(() =>
                {
                    if (scene is null)
                    {
                        // Scène supprimée pendant la lecture : message clair, pas d'exception.
                        TryApplyLoadError(ticket, sceneId, Strings.SceneNotFoundError);
                        return;
                    }

                    var apply = _coordinator.TryCompleteLoad(ticket, sceneId, page, pending, scene, out var recalc);
                    switch (apply)
                    {
                        case LoadApply.Stale:
                            // Périmé : jeté. Libère _loading seulement si aucun chargement
                            // plus récent ne l'a pris en charge.
                            if (ticket.Version == _coordinator.LoadVersion)
                                _loading = false;
                            break;
                        case LoadApply.NothingNew:
                            _loading = false;
                            _loadError = null; // le chargement a réussi : effacer l'erreur de chargement/recalcul
                            break;
                        case LoadApply.Applied:
                            _loading = false;
                            _loadError = null;
                            // Suivi du bas : mémoriser SEULEMENT la demande (portée par le
                            // coordinateur). Les nouvelles lignes n'arrivent qu'au recalcul,
                            // au moins une image plus tard : c'est lui qui déclenchera le
                            // défilement, et la demande lui survit s'il est remplacé.
                            if (followBottom)
                                _coordinator.RequestFollowBottom();
                            if (recalc is not null)
                                StartRecalc(recalc);
                            break;
                    }
                });
            }
            catch (Exception ex)
            {
                // Journaliser l'exception SANS le texte des messages ; surtout, ne pas
                // laisser _loading vrai sans message affiché.
                Plugin.Log.Error(ex, "[SceneLog] Échec du chargement de la vue lecture (textes des messages non journalisés).");
                _ = Plugin.Framework.RunOnTick(() => TryApplyLoadError(ticket, sceneId, ex.Message));
            }
        });
    }

    /// <summary>
    /// Affiche une erreur de chargement si le ticket est encore courant (sinon jetée).
    /// Libère _loading si aucun chargement plus récent ne s'en charge.
    /// </summary>
    private void TryApplyLoadError(LoadTicket ticket, Guid sceneId, string message)
    {
        if (ticket.Version != _coordinator.LoadVersion || sceneId != _coordinator.SceneId || !IsOpen)
        {
            if (ticket.Version == _coordinator.LoadVersion)
                _loading = false;
            return;
        }

        _loadError = message; // Mémorisé : pas de nouvel essai automatique.
        _loading = false;
    }

    // ---------------------------------------------------------------- Recalcul arrière-plan

    /// <summary>
    /// Lance le recalcul (Clean + BuildRows) en ARRIÈRE-PLAN sur l'instantané de la
    /// demande — jamais sur le fil du jeu (une longue scène figerait le jeu). Seule
    /// l'affectation passe par RunOnTick, et seulement si c'est le dernier recalcul
    /// demandé pour la scène courante (sinon le résultat est jeté).
    /// </summary>
    private void StartRecalc(RecalcRequest request)
    {
        // « Chargement… » reste affiché tant que le recalcul n'est pas terminé.
        _recalcInProgress = true;
        _ = Task.Run(() =>
        {
            try
            {
                var cleaned = SceneCleaner.Clean(request.Scene, request.Entries);
                var rows = SceneReading.BuildRows(request.Scene, cleaned, request.Entries, showHidden: true);
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    if (_coordinator.TryCompleteRecalc(request, rows, out var followBottom))
                    {
                        _recalcInProgress = false;
                        _loadError = null;
                        // C'est le recalcul appliqué qui déclenche le défilement,
                        // avec LES NOUVELLES lignes (pas celles de l'image précédente).
                        if (followBottom)
                            _scrollToBottom = true;
                    }
                    else if (request.Version == _coordinator.RecalcVersion)
                    {
                        // Périmé par changement de scène (OpenScene a déjà réinitialisé)
                        // : ne pas laisser l'état « recalcul en cours » coincé. Si un
                        // recalcul plus récent existe, c'est lui qui porte l'état.
                        _recalcInProgress = false;
                    }
                });
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "[SceneLog] Échec du recalcul de la vue lecture (textes des messages non journalisés).");
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    if (request.Version == _coordinator.RecalcVersion
                        && request.SceneId == _coordinator.SceneId && IsOpen)
                    {
                        _loadError = ex.Message;
                        _recalcInProgress = false; // un recalcul en échec libère l'état
                    }
                });
            }
        });
    }

    // ---------------------------------------------------------------- Modifications (lot 6.2)

    /// <summary>
    /// Exécute une modification de lecture via le use case (sérialisé, une par une),
    /// en arrière-plan. Au succès : le coordinateur applique la scène et demande un
    /// recalcul SANS relire le journal et SANS bouger le défilement. Ne touche pas à
    /// _loading : chargements et modifications ont chacun leur cycle de vie.
    /// <paramref name="aliasKeyClearedOnSuccess"/> : clé dont le brouillon d'alias est
    /// retiré après un succès (panneau comme « Renommer ») ; conservé en cas d'échec.
    /// Erreur affichée ici, jamais dans le chat.
    /// </summary>
    private void RunModification(Action<Scene> update, string? aliasKeyClearedOnSuccess = null)
    {
        if (_sceneId is not { } sceneId)
            return;
        var modVersion = _coordinator.BeginModification();
        _modificationsInProgress++;
        _ = Task.Run(async () =>
        {
            try
            {
                var updated = await _plugin.UpdateSceneReading.ExecuteAsync(sceneId, update);
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    _modificationsInProgress--;
                    if (_coordinator.TryCompleteModification(modVersion, sceneId, updated, out var recalc))
                    {
                        _modError = null; // une modification réussie n'efface que l'erreur de modification
                        if (aliasKeyClearedOnSuccess is not null)
                            _aliasDrafts.Remove(aliasKeyClearedOnSuccess);
                        if (recalc is not null)
                            StartRecalc(recalc); // _scrollToBottom volontairement non touché
                    }
                });
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "[SceneLog] Échec d'une modification de lecture (textes des messages non journalisés).");
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    _modificationsInProgress--;
                    if (modVersion == _coordinator.ModificationVersion
                        && sceneId == _coordinator.SceneId && IsOpen)
                        _modError = ex.Message;
                });
            }
        });
    }

    // ---------------------------------------------------------------- Filtre

    private List<SceneDisplayRow> FilteredRows()
    {
        var rowsVersion = _coordinator.RowsVersion;
        if (_filterRowsVersion != rowsVersion || _filterQuery != _searchQuery || _filterShowHidden != _showHidden)
        {
            var all = _coordinator.Rows;
            IReadOnlyList<SceneDisplayRow> visible = _showHidden
                ? all
                : all.Where(r => !r.IsHidden).ToList();
            // Recherche dans le texte AFFICHÉ (alias compris, préfixes pliés) : ce que
            // le joueur voit, pas row.Text brut (retouche 8.3).
            var scene = _coordinator.Scene ?? new Scene();
            var replacer = Replacer();
            _filteredRows = SceneReading.FilterRows(visible, _searchQuery, r => SceneRowText.Format(scene, r, replacer).Text);
            _filterRowsVersion = rowsVersion;
            _filterQuery = _searchQuery;
            _filterShowHidden = _showHidden;
            _rowsVersion++;
        }
        return _filteredRows;
    }

    // ---------------------------------------------------------------- Remplaceur d'alias (partagé avec l'export)

    private AliasReplacer Replacer()
    {
        var version = _coordinator.RowsVersion;
        if (_replacer is null || _replacerVersion != version)
        {
            var scene = _coordinator.Scene ?? new Scene();
            // Mêmes personnes connues que l'export : locuteurs de la scène, participants
            // choisis, locuteurs des lignes.
            var known = new List<Speaker>();
            known.AddRange(scene.Speakers);
            known.AddRange(scene.SelectedParticipants);
            foreach (var r in _coordinator.Rows)
            {
                if (r.Speaker is not null)
                    known.Add(r.Speaker);
            }
            _replacer = new AliasReplacer(scene, known, includeWorld: false);
            _replacerVersion = version;
        }
        return _replacer;
    }

    // ---------------------------------------------------------------- Zone des lignes (virtualisée)

    private void DrawRowsZone(float width, float height)
    {
        // AlwaysVerticalScrollbar : la largeur ne change pas quand la barre apparaît.
        // Largeur mesurée DANS le BeginChild.
        if (ImGui.BeginChild("##reader_rows", new Vector2(width, height), false, ImGuiWindowFlags.AlwaysVerticalScrollbar))
        {
            var rows = FilteredRows();
            if (rows.Count == 0)
            {
                // « Chargement… » tant qu'un chargement OU un recalcul est en cours :
                // les nouvelles lignes n'arrivent qu'à la fin du recalcul.
                if (_loading || _recalcInProgress)
                    ImGui.TextUnformatted(Strings.LoadingLabel);
                else if (_loadError is null && _modError is null)
                    ImGui.TextUnformatted(Strings.NoRowsLabel);
            }
            else
            {
                var innerWidth = ImGui.GetContentRegionAvail().X;
                if (innerWidth > 0)
                {
                    // « Suivre le bas » seulement si le joueur y est déjà (mesuré avant que
                    // le nouveau contenu n'étende la zone défilable).
                    var atBottom = ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 2f;

                    EnsureHeights(rows, innerWidth);

                    // Réserve la hauteur totale pour la barre de défilement.
                    ImGui.Dummy(new Vector2(0, _totalHeight));

                    var scrollY = ImGui.GetScrollY();
                    var viewH = ImGui.GetWindowHeight();
                    var rowSpacing = 8f * ImGuiHelpers.GlobalScale;
                    var top = scrollY - rowSpacing;
                    var bottom = scrollY + viewH + rowSpacing;

                    var y = 0f;
                    foreach (var row in rows)
                    {
                        var layout = _layoutCache[row.PositionId];
                        var h = layout.Height;
                        if (y + h >= top && y <= bottom)
                        {
                            ImGui.SetCursorPos(new Vector2(0, y));
                            DrawRow(row, layout, innerWidth, y);
                        }
                        y += h;
                    }

                    // Viser la NOUVELLE hauteur (SetScrollY(GetScrollMaxY()) utiliserait le
                    // maximum de l'image précédente) : ImGui borne à l'image suivante.
                    // Première ouverture de la scène en cours : toujours en bas ; ensuite,
                    // seulement si le joueur y était.
                    if (_scrollToBottom && (atBottom || _firstScroll))
                    {
                        ImGui.SetScrollY(_totalHeight);
                        _firstScroll = false;
                    }
                    _scrollToBottom = false;
                }
            }
        }
        ImGui.EndChild();
    }

    /// <summary>
    /// Mises en page en cache, recalculées si la largeur, la police ou les données
    /// changent. La hauteur suit EXACTEMENT le dessin (même <see cref="ComputeLayout"/>).
    /// </summary>
    private void EnsureHeights(List<SceneDisplayRow> rows, float width)
    {
        var font = ImGui.GetFontSize();
        if (width == _cacheWidth && font == _cacheFont && _rowsVersion == _cacheRowsVersion)
            return;

        _cacheWidth = width;
        _cacheFont = font;
        _cacheRowsVersion = _rowsVersion;
        _layoutCache.Clear();
        _totalHeight = 0;

        foreach (var row in rows)
        {
            var layout = ComputeLayout(row, width);
            _layoutCache[row.PositionId] = layout;
            _totalHeight += layout.Height;
        }
    }

    /// <summary>Largeur de la colonne d'heure fixe (« 00:00 » + espace).</summary>
    private static float TimeColumnWidth()
        => ImGui.CalcTextSize("00:00").X + 8f * ImGuiHelpers.GlobalScale;

    /// <summary>
    /// Calcule la mise en page d'une ligne — UNIQUE source de vérité pour la mesure
    /// (EnsureHeights) et le dessin (DrawRow). Séparateur de lieu centré ; sinon texte
    /// composé par <see cref="SceneRowText"/> (règle partagée avec l'export), largeur
    /// de texte réduite de la colonne d'heure et — pour une ligne masquée — de la
    /// largeur de la raison (réservée, le texte ne passe jamais dessous).
    /// </summary>
    private RowLayout ComputeLayout(SceneDisplayRow row, float width)
    {
        var s = ImGuiHelpers.GlobalScale;
        var rowSpacing = 8f * s;

        if (row.IsPlaceChange && !row.IsHidden)
        {
            var separator = string.Format(Strings.PlaceChangeSeparator, row.Text);
            return new RowLayout(null, null, 0f, ImGui.GetTextLineHeight() + rowSpacing, true, separator);
        }

        var scene = _coordinator.Scene ?? new Scene();
        var display = SceneRowText.Format(scene, row, Replacer());
        var reasonLabel = display.Reason is { } reason
            ? $"({Strings.HiddenReasonLabel(reason)})"
            : null;
        var reasonWidth = reasonLabel is null ? 0f : ImGui.CalcTextSize(reasonLabel).X + 8f * s;
        var textWidth = Math.Max(0f, width - TimeColumnWidth() - reasonWidth);
        var textHeight = ImGui.CalcTextSize(display.Text, false, textWidth).Y;
        return new RowLayout(display, reasonLabel, textWidth, textHeight + rowSpacing, false, "");
    }

    private void DrawRow(SceneDisplayRow row, RowLayout layout, float width, float y)
    {
        var s = ImGuiHelpers.GlobalScale;
        var min = ImGui.GetCursorScreenPos();
        var max = new Vector2(min.X + width, min.Y + layout.Height);
        var hovered = ImGui.IsMouseHoveringRect(min, max);
        var menuOnRow = _menuOpen && _menuPositionId == row.PositionId;

        // Fond #2C2C31 au survol et tant que le menu de la ligne est ouvert.
        if (hovered || menuOnRow)
            ImGui.GetWindowDrawList().AddRectFilled(min, max, ImGui.GetColorU32(UiColors.RowHoverBackground));

        if (layout.IsSeparator)
        {
            // Changement de lieu : centré.
            var size = ImGui.CalcTextSize(layout.SeparatorText);
            ImGui.GetWindowDrawList().AddText(
                new Vector2(min.X + (width - size.X) / 2f, min.Y),
                ImGui.GetColorU32(UiColors.LabelText),
                layout.SeparatorText);
        }
        else
        {
            var display = layout.Display!;
            var timeColWidth = TimeColumnWidth();

            // Colonne d'heure fixe en #B9B9C2.
            var time = TimeZoneInfo.ConvertTime(row.At, TimeZoneInfo.Local).ToString("HH:mm");
            ImGui.GetWindowDrawList().AddText(
                new Vector2(min.X, min.Y),
                ImGui.GetColorU32(UiColors.LabelText),
                time);

            // Texte : les lignes suivantes d'un long message s'alignent SOUS le texte,
            // pas sous l'heure (wrap à textX + TextWidth). TextUnformatted : jamais
            // interprété comme un format ImGui (« % »).
            ImGui.SetCursorPos(new Vector2(timeColWidth, y));
            ImGui.PushTextWrapPos(timeColWidth + layout.TextWidth);
            if (row.IsHidden)
                ImGui.PushStyleColor(ImGuiCol.Text, ColHidden);
            ImGui.TextUnformatted(display.Text);
            if (row.IsHidden)
                ImGui.PopStyleColor();
            ImGui.PopTextWrapPos();

            // Nom en couleur : toute la ligne est dessinée en blanc, puis le nom est
            // redessiné par-dessus (AddText, même position) — sauf s'il est plus large
            // que la ligne.
            if (display.NamePrefix is { } name && _coordinator.Scene is { } scene)
            {
                var nameWidth = ImGui.CalcTextSize(name).X;
                if (nameWidth <= layout.TextWidth)
                {
                    ImGui.GetWindowDrawList().AddText(
                        new Vector2(min.X + timeColWidth, min.Y),
                        ImGui.GetColorU32(SpeakerColors.For(scene, row.Speaker)),
                        name);
                }
            }

            // Ligne masquée : raison à la fin en #B9B9C2 (badge en bas à droite ; sa
            // largeur est réservée dans TextWidth).
            if (layout.ReasonLabel is { } reasonLabel)
            {
                var reasonWidth = ImGui.CalcTextSize(reasonLabel).X;
                ImGui.GetWindowDrawList().AddText(
                    new Vector2(min.X + width - reasonWidth, max.Y - 8f * s - ImGui.GetTextLineHeight()),
                    ImGui.GetColorU32(UiColors.LabelText),
                    reasonLabel);
            }
        }

        // Clic droit : menu contextuel (drapeau seulement ; OpenPopup sera appelé au
        // niveau de la fenêtre, même niveau que BeginPopup).
        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            OpenRowMenu(row);
    }

    // ---------------------------------------------------------------- Panneau d'options (lot 8.3)

    /// <summary>Canaux présents dans la scène, recalculés quand les entrées changent.</summary>
    private List<SceneChannel> PresentChannels()
    {
        if (_channelsVersion != _coordinator.EntriesVersion)
        {
            _presentChannels = _coordinator.Entries.Select(e => e.Channel).Distinct()
                .Where(c => c != SceneChannel.PlaceChange).OrderBy(c => c).ToList();
            _channelsVersion = _coordinator.EntriesVersion;
        }
        return _presentChannels;
    }

    /// <summary>
    /// Panneau d'options à droite : 290 px, fond #1B1B1E, défilant, ouvert par défaut.
    /// Remplace l'ancien panneau repliable. Dans l'ordre : lignes masquées (N),
    /// personnes et alias, canaux (deux colonnes), nettoyage, pied.
    /// </summary>
    private void DrawOptionsPanel(float height)
    {
        if (_coordinator.Scene is not { } scene)
            return;

        var s = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.ColumnBackground);
        if (ImGui.BeginChild("##options_panel", new Vector2(290f * s, height), false, ImGuiWindowFlags.AlwaysVerticalScrollbar))
        {
            var busy = _modificationsInProgress > 0;
            ImGui.BeginDisabled(busy);

            // Montrer les lignes masquées (N).
            var showHidden = _showHidden;
            if (ImGui.Checkbox(string.Format(Strings.ShowHiddenCountLabel, SceneReading.CountHidden(_coordinator.Rows)), ref showHidden))
                _showHidden = showHidden;

            ImGui.Separator();

            // Personnes et alias : une ligne par personne.
            ImGui.TextColored(UiColors.CellTitleText, Strings.PeopleAndAliasesHeader);
            foreach (var speaker in scene.Speakers)
                DrawPersonOptionRow(scene, speaker);

            ImGui.Separator();

            // Canaux : cases sur deux colonnes, seulement ceux présents, jamais PlaceChange.
            ImGui.TextColored(UiColors.CellTitleText, Strings.ReadingChannelsHeader);
            if (ImGui.BeginTable("##reader_channels", 2, ImGuiTableFlags.SizingStretchSame, new Vector2(0, 0)))
            {
                foreach (var channel in PresentChannels())
                {
                    ImGui.TableNextColumn();
                    ImGui.PushID($"chan-{channel}");
                    var visible = !scene.ExcludedChannels.Contains(channel);
                    if (ImGui.Checkbox(Strings.ChannelLabel(channel), ref visible))
                    {
                        var ch = channel;
                        var nowExcluded = !visible;
                        RunModification(sc => SceneReadingModifiers.SetExcludedChannel(sc, ch, nowExcluded));
                    }
                    ImGui.PopID();
                }
                ImGui.EndTable();
            }

            ImGui.Separator();

            // Nettoyage : les deux cases actuelles.
            ImGui.TextColored(UiColors.CellTitleText, Strings.ReadingCleaningHeader);
            var keepRolls = scene.Cleaning.KeepRolls;
            if (ImGui.Checkbox(Strings.KeepRollsLabel, ref keepRolls))
            {
                var value = keepRolls;
                RunModification(sc => SceneReadingModifiers.SetKeepRolls(sc, value));
            }
            var simpleParentheses = scene.Cleaning.CleanSimpleParentheses;
            if (ImGui.Checkbox(Strings.CleanSimpleParenthesesLabel, ref simpleParentheses))
            {
                var value = simpleParentheses;
                RunModification(sc => SceneReadingModifiers.SetCleanSimpleParentheses(sc, value));
            }

            ImGui.Separator();

            // Pied.
            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
            ImGui.TextWrapped(Strings.ReadingOptionsFooter);
            ImGui.PopStyleColor();

            ImGui.EndDisabled();
        }
        ImGui.EndChild();
        ImGui.PopStyleColor();
    }

    /// <summary>
    /// Une personne du panneau : case (cochée = affichée), pastille de sa couleur,
    /// VRAI nom (le monde distingue les homonymes, en #B9B9C2) ; champ d'alias dont le
    /// texte d'aide est « Alias » (l'alias sauvegardé est déjà dans le champ).
    /// Alias enregistré en quittant le champ ou avec Entrée (IsItemDeactivatedAfterEdit),
    /// seulement s'il a changé ; Échap annule.
    /// </summary>
    private void DrawPersonOptionRow(Scene scene, Speaker speaker)
    {
        var s = ImGuiHelpers.GlobalScale;
        ImGui.PushID($"person-{speaker.Key}");

        // Case (cochée = affichée) + pastille de couleur + VRAI nom.
        var visible = !scene.ExcludedSpeakers.Contains(speaker.Key);
        var visibleValue = visible;
        if (ImGui.Checkbox("##visible", ref visibleValue))
        {
            var key = speaker.Key;
            var nowExcluded = !visibleValue;
            RunModification(sc => SceneReadingModifiers.SetExcludedSpeaker(sc, key, nowExcluded));
        }
        ImGui.SameLine();
        UiTheme.DrawDot(SpeakerColors.For(scene, speaker), s);
        ImGui.SameLine();
        var info = PersonNameLabel.Info(scene, speaker);
        ImGui.TextUnformatted(info.Name);
        if (info.HasHomonym && info.World is not null)
        {
            ImGui.SameLine();
            ImGui.TextColored(UiColors.LabelText, info.World);
        }

        // Champ d'alias : texte d'aide « Alias » (l'alias sauvegardé est déjà dedans).
        var savedAlias = scene.Aliases.TryGetValue(speaker.Key, out var a) ? a : null;
        var saved = savedAlias ?? "";
        var draft = _aliasDrafts.TryGetValue(speaker.Key, out var d) ? d : saved;
        var edited = draft;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        ImGui.InputTextWithHint("##alias", Strings.AliasLabel, ref edited, 100, ImGuiInputTextFlags.EnterReturnsTrue);
        if (ImGui.IsItemActive() && ImGui.IsKeyPressed(ImGuiKey.Escape))
            _aliasCancelKey = speaker.Key;

        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            if (_aliasCancelKey == speaker.Key)
            {
                // Échap : annulé, on restaure l'alias sauvegardé.
                _aliasCancelKey = null;
                _aliasDrafts[speaker.Key] = saved;
            }
            else
            {
                _aliasDrafts.Remove(speaker.Key);
                if (edited != saved) // seulement s'il a changé
                {
                    var key = speaker.Key;
                    var value = edited;
                    RunModification(sc => SceneReadingModifiers.SetAlias(sc, key, value), aliasKeyClearedOnSuccess: key);
                }
            }
        }
        else if (edited != draft)
        {
            _aliasDrafts[speaker.Key] = edited; // brouillon conservé pendant la frappe
        }

        ImGui.PopID();
    }

    // ---------------------------------------------------------------- Menu contextuel (lot 6.2, refonte 8.3)

    /// <summary>
    /// Capture le menu contextuel d'une ligne. Garde les Ids, le locuteur et la scène DU
    /// CLIC : la liste peut changer pendant que le menu est ouvert. N'ouvre PAS la popup
    /// ici (dans la zone des lignes) : un drapeau est posé, OpenPopup sera appelé au
    /// niveau de la fenêtre (même niveau que BeginPopup).
    /// </summary>
    private void OpenRowMenu(SceneDisplayRow row)
    {
        if (_sceneId is not { } sceneId || _coordinator.Scene is not { } scene)
            return;

        _menuSceneId = sceneId;
        _menuSourceIds = row.SourceIds;
        _menuIsHidden = row.IsHidden;
        _menuSpeakerKey = row.Speaker?.Key;
        _menuSpeakerExcluded = row.Speaker is not null && scene.ExcludedSpeakers.Contains(row.Speaker.Key);
        _menuDisplayName = row.DisplayName;
        _renameSpeakerName = row.Speaker?.Name ?? row.DisplayName;
        _renameSpeakerWorld = row.Speaker?.World;
        _menuHasManual = row.SourceIds.Any(id => scene.Overrides.ContainsKey(id));
        _menuPositionId = row.PositionId;
        _menuPopupId = $"##rowmenu_{row.PositionId}";
        _menuOpen = true;
        _menuRequested = true;
    }

    /// <summary>Ouvre la popup du menu au niveau de la fenêtre, si un clic droit l'a demandé.</summary>
    private void OpenPendingRowMenu()
    {
        if (!_menuRequested)
            return;
        _menuRequested = false;
        ImGui.OpenPopup(_menuPopupId);
    }

    private void DrawRowMenu()
    {
        if (!_menuOpen)
            return;

        if (ImGui.BeginPopup(_menuPopupId))
        {
            var busy = _modificationsInProgress > 0;
            var clicked = false;

            // Captures locales : le menu garde les Ids du clic, même si la liste change.
            var ids = _menuSourceIds;
            var speakerKey = _menuSpeakerKey;

            if (!_menuIsHidden)
                clicked |= MenuItemAction(Strings.MenuHideLine, busy,
                    () => RunModification(s => SceneReadingModifiers.SetOverride(s, ids, EntryOverride.Hide)));
            else
                clicked |= MenuItemAction(Strings.MenuShowLine, busy,
                    () => RunModification(s => SceneReadingModifiers.SetOverride(s, ids, EntryOverride.Show)));

            if (_menuHasManual)
                clicked |= MenuItemAction(Strings.MenuAutoChoice, busy,
                    () => RunModification(s => SceneReadingModifiers.RemoveOverrides(s, ids)));

            if (speakerKey is not null)
            {
                // « Masquer {nom} » ou « Afficher {nom} » selon l'état au clic.
                var personLabel = string.Format(
                    _menuSpeakerExcluded ? Strings.MenuShowPersonFormat : Strings.MenuHidePersonFormat,
                    _menuDisplayName);
                var nowExcluded = !_menuSpeakerExcluded;
                clicked |= MenuItemAction(personLabel, busy,
                    () => RunModification(s => SceneReadingModifiers.SetExcludedSpeaker(s, speakerKey, nowExcluded)));

                if (ImGui.MenuItem(string.Format(Strings.MenuAliasPersonFormat, _menuDisplayName), false, !busy))
                {
                    // Le clic pose SEULEMENT un drapeau : OpenPopup sera appelé après le
                    // EndPopup du menu, au même niveau que BeginPopupModal. Appelé ici,
                    // dans la popup du menu, l'identifiant dépendrait de la fenêtre
                    // courante et ne correspondrait pas à celui de BeginPopupModal.
                    _renameRequested = true;
                    _renameSpeakerKey = speakerKey;
                    _renameDisplayName = _menuDisplayName;
                    _menuOpen = false;
                    ImGui.CloseCurrentPopup();
                }
            }

            if (clicked)
            {
                _menuOpen = false;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
        else
        {
            _menuOpen = false;
        }

        // Le menu ne doit agir que sur la scène du clic.
        if (_menuOpen && _menuSceneId != _sceneId)
            _menuOpen = false;
    }

    private bool MenuItemAction(string label, bool busy, Action action)
    {
        if (ImGui.MenuItem(label, false, !busy))
        {
            action();
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- Renommage (alias)

    private void DrawRenamePopup()
    {
        // Drapeau posé par le menu : OpenPopup ICI, au niveau de la fenêtre,
        // même niveau que BeginPopupModal (les identifiants correspondent).
        if (_renameRequested)
        {
            _renameRequested = false;
            if (_renameSpeakerKey is { } key)
            {
                _renameDraft = _coordinator.Scene is not null
                    && _coordinator.Scene.Aliases.TryGetValue(key, out var alias)
                    ? alias
                    : _renameDisplayName;
                _renameOpen = true;
                _renameFocusPending = true; // champ actif à l'ouverture
                ImGui.OpenPopup(RenamePopupId);
            }
        }

        if (!_renameOpen)
            return;

        if (ImGui.BeginPopupModal(RenamePopupId, ref _renameOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextUnformatted(Strings.RenameAliasTitle);

            // Vrai nom et monde de la personne concernée (retouche 8.3).
            var who = _renameSpeakerWorld is null
                ? _renameSpeakerName
                : $"{_renameSpeakerName} ({_renameSpeakerWorld})";
            ImGui.TextColored(UiColors.LabelText, who);

            var busy = _modificationsInProgress > 0;
            var validate = false;

            // Champ actif à l'ouverture.
            if (_renameFocusPending)
            {
                ImGui.SetKeyboardFocusHere();
                _renameFocusPending = false;
            }
            ImGui.SetNextItemWidth(260f * ImGuiHelpers.GlobalScale);
            if (ImGui.InputText(Strings.AliasLabel, ref _renameDraft, 100, ImGuiInputTextFlags.EnterReturnsTrue))
                validate = true; // Entrée valide

            if (ImGui.IsKeyPressed(ImGuiKey.Escape))
            {
                // Échap annule.
                _renameOpen = false;
                ImGui.CloseCurrentPopup();
            }
            else
            {
                if (!busy && ImGui.Button(Strings.ValidateButton))
                    validate = true;
                ImGui.SameLine();
                if (ImGui.Button(Strings.CancelButton))
                {
                    _renameOpen = false;
                    ImGui.CloseCurrentPopup();
                }

                if (validate && !busy)
                {
                    var key = _renameSpeakerKey;
                    var draft = _renameDraft;
                    _renameOpen = false;
                    ImGui.CloseCurrentPopup();
                    if (key is not null)
                        RunModification(s => SceneReadingModifiers.SetAlias(s, key, draft), aliasKeyClearedOnSuccess: key);
                }
            }
            ImGui.EndPopup();
        }
        else if (!_renameOpen)
        {
            _renameFocusPending = false;
        }
    }
}
