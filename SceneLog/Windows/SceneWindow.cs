using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using SceneLog.Domain.Cleaning;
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
/// Vue lecture d'une scène (lots 6.1 et 6.2). Lecture seule sur le journal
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
/// </summary>
public sealed class SceneWindow : Window
{
    private static readonly Vector4 ColError = new(0.64f, 0.17f, 0.17f, 1f);
    private static readonly Vector4 ColHidden = new(0.55f, 0.55f, 0.55f, 1f);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
    private const float RowSpacing = 4f;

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

    // Menu contextuel : garde les Ids et la scène DU CLIC
    private bool _menuOpen;
    private string _menuPopupId = "";
    private Guid _menuSceneId;
    private IReadOnlyList<int> _menuSourceIds = [];
    private bool _menuIsHidden;
    private bool _menuHasManual;
    private string? _menuSpeakerKey;
    private string _menuDisplayName = "";

    // Renommage (alias) : le clic pose un drapeau, OpenPopup est appelé au niveau
    // de la fenêtre enfant (même niveau que BeginPopupModal), pas dans le menu.
    private bool _renameOpen;
    private bool _renameRequested;
    private const string RenamePopupId = "##rename_alias";
    private string? _renameSpeakerKey;
    private string _renameDisplayName = "";
    private string _renameDraft = "";

    // Brouillons d'alias du panneau (sauvegarde à la validation, pas à chaque lettre)
    private readonly Dictionary<string, string> _aliasDrafts = new();

    // Canaux présents dans la scène : recalculés quand les entrées changent
    private List<SceneChannel> _presentChannels = [];
    private int _channelsVersion = -1;

    // Cache des hauteurs (liste virtualisée)
    private readonly Dictionary<int, float> _heightCache = new();
    private float _cacheWidth = -1;
    private float _cacheFont = -1;
    private int _cacheRowsVersion = -1;
    private float _totalHeight;

    /// <summary>Initialise une nouvelle instance de la vue lecture.</summary>
    public SceneWindow(Plugin plugin)
        : base(Strings.SceneReaderTitle)
    {
        _plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 300),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(720, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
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
        _menuOpen = false;
        _renameOpen = false;
        _renameRequested = false;
        _aliasDrafts.Clear();
        _rowsVersion++;
        _filterRowsVersion = -1;
        _heightCache.Clear();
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

        // Fin de scène : la scène affichée cesse d'être en cours → dernier rafraîchissement
        // (différé si un chargement est déjà lancé, voir plus bas).
        var isCurrentNow = _plugin.Recorder.ActiveSceneId == sceneId;
        if (_isCurrentScene && !isCurrentNow)
            _finalRefreshPending = true;
        _isCurrentScene = isCurrentNow;

        ImGui.TextUnformatted(_sceneTitle);
        if (_isCurrentScene)
        {
            ImGui.SameLine();
            ImGui.TextUnformatted(Strings.CurrentSceneTag);
        }

        ImGui.InputText(Strings.SearchLabel, ref _searchQuery, 100);
        ImGui.SameLine();
        ImGui.Checkbox(Strings.ShowHiddenLabel, ref _showHidden);

        if (_coordinator.IgnoredLines > 0)
            ImGui.TextUnformatted(string.Format(Strings.IgnoredLinesLabel, _coordinator.IgnoredLines));

        if (_loadError is not null)
            ImGui.TextColored(ColError, _loadError);
        if (_modError is not null)
            ImGui.TextColored(ColError, _modError);

        DrawOptionsPanel();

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

        var rows = FilteredRows();
        if (rows.Count == 0)
        {
            // « Chargement… » tant qu'un chargement OU un recalcul est en cours :
            // les nouvelles lignes n'arrivent qu'à la fin du recalcul.
            if (_loading || _recalcInProgress)
                ImGui.TextUnformatted(Strings.LoadingLabel);
            else if (_loadError is null && _modError is null)
                ImGui.TextUnformatted(Strings.NoRowsLabel);
            return;
        }

        DrawRows(rows);
    }

    // ---------------------------------------------------------------- Chargement arrière-plan

    /// <summary>
    /// Lance un chargement en arrière-plan. En incrémental (rafraîchissement), part de
    /// l'offset et des entrées déjà lues (capturés par le ticket du coordinateur) ;
    /// sinon relit tout (ouverture de la vue). Métadonnées : copie mémoire SEULEMENT si
    /// la scène est active (le recorder garde la dernière scène arrêtée, dont la copie
    /// masquerait le disque) ; sinon flush puis disque. L'application passe par le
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
                // 1. PeekPending AVANT le disque, pour TOUTE scène : une scène qui vient
                //    de s'arrêter peut encore avoir des entrées en file. Une entrée écrite
                //    entre les deux lectures ne doit pas disparaître.
                var pending = _plugin.Recorder.PeekPending()
                    .Where(p => p.SceneId == sceneId).Select(p => p.Entry).ToList();
                // 2. Disque, par page incrémentale (ne relit pas tout le fichier).
                var page = await _plugin.LoadEntriesPageAsync(sceneId, ticket.Offset);
                // 3. Métadonnées.
                Scene? scene;
                if (_plugin.Recorder.ActiveSceneId == sceneId)
                {
                    // Scène ACTIVE : copie mémoire (une scène qui vient de démarrer n'a
                    // peut-être rien sur le disque).
                    var mem = _plugin.Recorder.CurrentScene;
                    scene = mem is not null && mem.Id == sceneId ? mem : null;
                }
                else
                {
                    // Scène arrêtée : flush, puis disque (la copie mémoire du recorder,
                    // qui garde la dernière scène, masquerait les modifications écrites).
                    await _plugin.WriteQueue.FlushAsync();
                    scene = await _plugin.LoadSceneAsync(sceneId);
                }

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
            _filteredRows = SceneReading.FilterRows(visible, _searchQuery);
            _filterRowsVersion = rowsVersion;
            _filterQuery = _searchQuery;
            _filterShowHidden = _showHidden;
            _rowsVersion++;
        }
        return _filteredRows;
    }

    // ---------------------------------------------------------------- Panneau « Options de lecture » (lot 6.2)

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

    private void DrawOptionsPanel()
    {
        if (_coordinator.Scene is not { } scene)
            return;
        if (!ImGui.CollapsingHeader(Strings.ReadingOptionsHeader))
            return;

        // Contenu dans une zone défilante de hauteur fixe.
        if (ImGui.BeginChild("##options_panel", new Vector2(0, 220), true))
        {
            var busy = _modificationsInProgress > 0;
            ImGui.BeginDisabled(busy);
            ImGui.TextWrapped(Strings.ReadingOptionsHint);

            // Personnes affichées : une case par participant de la scène (cochée = affichée).
            ImGui.TextUnformatted(Strings.DisplayedSpeakersHeader);
            ImGui.TextWrapped(Strings.DisplayedSpeakersHint);
            foreach (var speaker in scene.Speakers)
            {
                ImGui.PushID($"hide-{speaker.Key}");
                var visible = !scene.ExcludedSpeakers.Contains(speaker.Key);
                if (ImGui.Checkbox(speaker.Key, ref visible))
                {
                    var key = speaker.Key;
                    var nowExcluded = !visible;
                    RunModification(s => SceneReadingModifiers.SetExcludedSpeaker(s, key, nowExcluded));
                }
                ImGui.PopID();
            }

            // Alias : sauvegarde à la validation (Entrée), pas à chaque lettre.
            ImGui.TextUnformatted(Strings.AliasesHeader);
            foreach (var speaker in scene.Speakers)
            {
                ImGui.PushID($"alias-{speaker.Key}");
                var draft = _aliasDrafts.TryGetValue(speaker.Key, out var d)
                    ? d
                    : scene.Aliases.TryGetValue(speaker.Key, out var a) ? a : "";
                var edited = draft;
                if (ImGui.InputText($"{speaker.Name}##alias", ref edited, 100, ImGuiInputTextFlags.EnterReturnsTrue))
                {
                    _aliasDrafts[speaker.Key] = edited;
                    var key = speaker.Key;
                    var value = edited;
                    RunModification(s => SceneReadingModifiers.SetAlias(s, key, value), aliasKeyClearedOnSuccess: key);
                }
                else if (edited != draft)
                {
                    _aliasDrafts[speaker.Key] = edited; // brouillon conservé pendant la frappe
                }
                ImGui.PopID();
            }

            // Canaux affichés : seulement ceux présents dans la scène, jamais PlaceChange.
            ImGui.TextUnformatted(Strings.DisplayedChannelsHeader);
            foreach (var channel in PresentChannels())
            {
                ImGui.PushID($"chan-{channel}");
                var visible = !scene.ExcludedChannels.Contains(channel);
                if (ImGui.Checkbox(Strings.ChannelLabel(channel), ref visible))
                {
                    var ch = channel;
                    var nowExcluded = !visible;
                    RunModification(s => SceneReadingModifiers.SetExcludedChannel(s, ch, nowExcluded));
                }
                ImGui.PopID();
            }

            // Options de nettoyage de la scène.
            var keepRolls = scene.Cleaning.KeepRolls;
            if (ImGui.Checkbox(Strings.KeepRollsLabel, ref keepRolls))
            {
                var value = keepRolls;
                RunModification(s => SceneReadingModifiers.SetKeepRolls(s, value));
            }
            var simpleParentheses = scene.Cleaning.CleanSimpleParentheses;
            if (ImGui.Checkbox(Strings.CleanSimpleParenthesesLabel, ref simpleParentheses))
            {
                var value = simpleParentheses;
                RunModification(s => SceneReadingModifiers.SetCleanSimpleParentheses(s, value));
            }

            ImGui.EndDisabled();
        }
        ImGui.EndChild();
    }

    // ---------------------------------------------------------------- Affichage virtualisé

    private void DrawRows(List<SceneDisplayRow> rows)
    {
        // AlwaysVerticalScrollbar : la largeur ne change pas quand la barre apparaît.
        // Largeur mesurée DANS le BeginChild.
        if (ImGui.BeginChild("##reader_rows", new Vector2(0, 0), false, ImGuiWindowFlags.AlwaysVerticalScrollbar))
        {
            var width = ImGui.GetContentRegionAvail().X;
            if (width > 0)
            {
                // « Suivre le bas » seulement si le joueur y est déjà (mesuré avant que
                // le nouveau contenu n'étende la zone défilable).
                var atBottom = ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 2f;

                EnsureHeights(rows, width);

                // Réserve la hauteur totale pour la barre de défilement.
                ImGui.Dummy(new Vector2(0, _totalHeight));

                var scrollY = ImGui.GetScrollY();
                var viewH = ImGui.GetWindowHeight();
                var top = scrollY - RowSpacing;
                var bottom = scrollY + viewH + RowSpacing;

                var y = 0f;
                foreach (var row in rows)
                {
                    var h = _heightCache[row.PositionId];
                    if (y + h >= top && y <= bottom)
                    {
                        ImGui.SetCursorPos(new Vector2(0, y));
                        DrawRow(row, width);
                        // Clic droit : menu contextuel (identifiant par PositionId).
                        if (ImGui.IsItemHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                            OpenRowMenu(row);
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

                DrawRowMenu();
                DrawRenamePopup();
            }
        }
        ImGui.EndChild();
    }

    /// <summary>
    /// Hauteurs en cache, recalculées si la largeur, la police ou les données changent.
    /// </summary>
    private void EnsureHeights(List<SceneDisplayRow> rows, float width)
    {
        var font = ImGui.GetFontSize();
        if (width == _cacheWidth && font == _cacheFont && _rowsVersion == _cacheRowsVersion)
            return;

        _cacheWidth = width;
        _cacheFont = font;
        _cacheRowsVersion = _rowsVersion;
        _heightCache.Clear();
        _totalHeight = 0;

        var lineHeight = ImGui.GetTextLineHeightWithSpacing();
        foreach (var row in rows)
        {
            float h;
            if (row.IsPlaceChange && !row.IsHidden)
            {
                h = lineHeight + RowSpacing;
            }
            else
            {
                h = ImGui.CalcTextSize(RowText(row), false, width).Y + RowSpacing;
            }
            _heightCache[row.PositionId] = h;
            _totalHeight += h;
        }
    }

    /// <summary>Texte composé d'une ligne — identique à la mesure et au dessin.</summary>
    private static string RowText(SceneDisplayRow row)
    {
        string text;
        if (row.IsPlaceChange)
        {
            // Séparateur « — Lieu — », sans heure ni nom.
            text = string.Format(Strings.PlaceChangeSeparator, row.Text);
        }
        else
        {
            var time = TimeZoneInfo.ConvertTime(row.At, TimeZoneInfo.Local).ToString("HH:mm");
            // Nom affiché (alias compris) y compris pour les lignes masquées ;
            // locuteur null : pas de nom vide.
            text = row.DisplayName.Length > 0
                ? $"{time} {row.DisplayName} : {row.Text}"
                : $"{time} {row.Text}";
        }

        if (row.IsHidden)
            text += $" ({Strings.HiddenReasonLabel(row.Reason!.Value)})";
        return text;
    }

    private static void DrawRow(SceneDisplayRow row, float width)
    {
        var text = RowText(row);
        if (row.IsHidden)
            ImGui.PushStyleColor(ImGuiCol.Text, ColHidden);

        // TextUnformatted : le texte n'est JAMAIS interprété comme un format ImGui (« % »).
        ImGui.PushTextWrapPos(width);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();

        if (row.IsHidden)
            ImGui.PopStyleColor();
    }

    // ---------------------------------------------------------------- Menu contextuel (lot 6.2)

    /// <summary>
    /// Ouvre le menu contextuel d'une ligne. Garde les Ids, le locuteur et la scène DU
    /// CLIC : la liste peut changer pendant que le menu est ouvert.
    /// </summary>
    private void OpenRowMenu(SceneDisplayRow row)
    {
        if (_sceneId is not { } sceneId || _coordinator.Scene is not { } scene)
            return;

        _menuSceneId = sceneId;
        _menuSourceIds = row.SourceIds;
        _menuIsHidden = row.IsHidden;
        _menuSpeakerKey = row.Speaker?.Key;
        _menuDisplayName = row.DisplayName;
        _menuHasManual = row.SourceIds.Any(id => scene.Overrides.ContainsKey(id));
        _menuPopupId = $"##rowmenu_{row.PositionId}";
        _menuOpen = true;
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
                clicked |= MenuItemAction(Strings.MenuHidePerson, busy,
                    () => RunModification(s => SceneReadingModifiers.SetExcludedSpeaker(s, speakerKey, excluded: true)));
                if (ImGui.MenuItem(Strings.MenuRename, false, !busy))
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
        // Drapeau posé par le menu : OpenPopup ICI, au niveau de la fenêtre enfant,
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
                ImGui.OpenPopup(RenamePopupId);
            }
        }

        if (!_renameOpen)
            return;

        if (ImGui.BeginPopupModal(RenamePopupId, ref _renameOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextUnformatted(Strings.RenameAliasTitle);
            ImGui.InputText(Strings.AliasLabel, ref _renameDraft, 100);

            var busy = _modificationsInProgress > 0;
            if (!busy && ImGui.Button(Strings.ValidateButton))
            {
                var key = _renameSpeakerKey;
                var draft = _renameDraft;
                _renameOpen = false;
                ImGui.CloseCurrentPopup();
                if (key is not null)
                    RunModification(s => SceneReadingModifiers.SetAlias(s, key, draft), aliasKeyClearedOnSuccess: key);
            }
            ImGui.SameLine();
            if (ImGui.Button(Strings.CancelButton))
            {
                _renameOpen = false;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
    }
}
