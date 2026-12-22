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
/// Vue lecture d'une scène (lot 6.1), en LECTURE SEULE : aucune modification de scène,
/// aucune écriture disque. Une seule instance qui change de scène. Chargement et
/// nettoyage en arrière-plan, sur des copies ; un résultat périmé (numéro de version,
/// autre scène, fenêtre fermée) est jeté ; un échec est affiché et mémorisé, sans
/// nouvel essai automatique. La scène en cours est rafraîchie au plus une fois par
/// seconde, seulement si de nouvelles entrées existent, par lecture incrémentale
/// (offset d'octets — ne relit pas tout le fichier). Liste virtualisée : seules les
/// lignes du viewport sont dessinées, hauteurs en cache.
/// </summary>
public sealed class SceneWindow : Window
{
    private static readonly Vector4 ColError = new(0.64f, 0.17f, 0.17f, 1f);
    private static readonly Vector4 ColHidden = new(0.55f, 0.55f, 0.55f, 1f);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
    private const float RowSpacing = 4f;

    private readonly Plugin _plugin;

    private Guid? _sceneId;
    private string _sceneTitle = "";
    private bool _isCurrentScene;

    // Chargement
    private int _loadVersion;
    private bool _loading;
    private string? _error;
    private int _dataVersion;
    private List<SceneEntry> _entries = [];
    private List<SceneDisplayRow> _allRows = [];
    private int _ignoredLines;
    private long _offset;
    private int _maxAppliedId;
    private DateTime _lastRefreshUtc = DateTime.MinValue;
    private bool _scrollToBottom;
    private bool _firstScroll;
    private bool _finalRefreshPending;

    // Filtre (recherche + bascule masquées), mis en cache
    private string _searchQuery = "";
    private bool _showHidden;
    private List<SceneDisplayRow> _filteredRows = [];
    private int _rowsVersion;
    private int _filterDataVersion = -1;
    private string? _filterQuery;
    private bool _filterShowHidden;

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
        _entries = [];
        _allRows = [];
        _filteredRows = [];
        _ignoredLines = 0;
        _offset = 0;
        _maxAppliedId = 0;
        _error = null;
        _searchQuery = "";
        _showHidden = false;
        _dataVersion++;
        _rowsVersion++;
        _heightCache.Clear();
        _cacheRowsVersion = -1;
        _lastRefreshUtc = DateTime.UtcNow; // l'intervalle d'1 s court dès l'ouverture
        _firstScroll = _isCurrentScene;   // première ouverture de la scène en cours : toujours en bas
        _finalRefreshPending = false;
        IsOpen = true;
        StartLoad(incremental: false);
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

        if (_ignoredLines > 0)
            ImGui.TextUnformatted(string.Format(Strings.IgnoredLinesLabel, _ignoredLines));

        if (_error is not null)
            ImGui.TextColored(ColError, _error);

        // Rafraîchissement final de fin de scène, après la fin du chargement en cours
        // s'il y en a un ; sinon rafraîchissement périodique de la scène en cours (≤ 1/s).
        if (_finalRefreshPending && !_loading)
        {
            _finalRefreshPending = false;
            _lastRefreshUtc = DateTime.UtcNow;
            StartLoad(incremental: true);
        }
        else if (_isCurrentScene && !_loading && DateTime.UtcNow - _lastRefreshUtc >= RefreshInterval)
        {
            _lastRefreshUtc = DateTime.UtcNow;
            StartLoad(incremental: true);
        }

        var rows = FilteredRows();
        if (rows.Count == 0)
        {
            if (_loading)
                ImGui.TextUnformatted(Strings.LoadingLabel);
            else if (_error is null)
                ImGui.TextUnformatted(Strings.NoRowsLabel);
            return;
        }

        DrawRows(rows);
    }

    // ---------------------------------------------------------------- Chargement arrière-plan

    /// <summary>
    /// Lance un chargement en arrière-plan. En incrémental (rafraîchissement), part de
    /// l'offset et des entrées déjà lues ; sinon relit tout (ouverture de la vue).
    /// Le try couvre lectures, fusion, nettoyage et construction des lignes : sinon
    /// _loading resterait vrai sans message.
    /// </summary>
    private void StartLoad(bool incremental)
    {
        var sceneId = _sceneId!.Value;
        var version = ++_loadVersion;
        var offset = incremental ? _offset : 0;
        var knownEntries = incremental ? _entries.ToList() : [];
        var knownIgnored = incremental ? _ignoredLines : 0;
        var maxAppliedId = incremental ? _maxAppliedId : 0;
        _loading = true;
        if (!incremental)
            _error = null;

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
                var page = await _plugin.LoadEntriesPageAsync(sceneId, offset);
                // 3. Métadonnées : copie en mémoire si l'Id correspond (scène en cours ou
                //    qui vient de s'arrêter — le recorder garde la dernière scène, et une
                //    scène qui vient de démarrer n'a peut-être rien sur le disque), sinon
                //    scene.json (ouverte en partage large, cf. FileSceneRepository).
                var memScene = _plugin.Recorder.CurrentScene;
                var scene = memScene is not null && memScene.Id == sceneId
                    ? memScene
                    : await _plugin.LoadSceneAsync(sceneId);

                if (scene is null)
                {
                    // Scène supprimée pendant la lecture : message clair, pas d'exception.
                    ApplyError(version, sceneId, Strings.SceneNotFoundError);
                    return;
                }

                var diskAll = SceneReading.MergeEntries(knownEntries, page.Entries);
                var merged = SceneReading.MergeEntries(diskAll, pending);

                // Rafraîchissement sans aucune nouvelle entrée : ne rien réappliquer.
                if (incremental && page.Entries.Count == 0 && !pending.Any(e => e.Id > maxAppliedId))
                {
                    ApplyNothing(version, sceneId);
                    return;
                }

                // Nettoyage sur des copies, en arrière-plan.
                var cleaned = SceneCleaner.Clean(scene, merged);
                var rows = SceneReading.BuildRows(scene, cleaned, merged, showHidden: true);
                var maxId = merged.Count > 0 ? merged.Max(e => e.Id) : maxAppliedId;

                ApplyData(version, sceneId, page.NextOffset, merged, rows, knownIgnored + page.IgnoredLines, maxId);
            }
            catch (Exception ex)
            {
                // Journaliser l'exception SANS le texte des messages ; surtout, ne pas
                // laisser _loading vrai sans message affiché.
                Plugin.Log.Error(ex, "[SceneLog] Échec du chargement de la vue lecture (textes des messages non journalisés).");
                ApplyError(version, sceneId, ex.Message);
            }
        });
    }

    private void ApplyData(int version, Guid sceneId, long nextOffset, List<SceneEntry> entries,
        List<SceneDisplayRow> rows, int ignoredLines, int maxId)
    {
        _ = Plugin.Framework.RunOnTick(() =>
        {
            if (SceneReading.IsStaleResult(version, _loadVersion, sceneId, _sceneId ?? Guid.Empty, IsOpen))
                return; // Résultat périmé : jeté.

            _offset = nextOffset;
            _entries = entries;
            _allRows = rows;
            _ignoredLines = ignoredLines;
            _maxAppliedId = maxId;
            _dataVersion++;
            _loading = false;
            _error = null;
            // Suivre le bas seulement pour la scène en cours (évalué à l'application).
            _scrollToBottom = _plugin.Recorder.ActiveSceneId == sceneId;
        });
    }

    private void ApplyError(int version, Guid sceneId, string message)
    {
        _ = Plugin.Framework.RunOnTick(() =>
        {
            if (SceneReading.IsStaleResult(version, _loadVersion, sceneId, _sceneId ?? Guid.Empty, IsOpen))
                return;

            _error = message; // Mémorisé : pas de nouvel essai automatique.
            _loading = false;
        });
    }

    private void ApplyNothing(int version, Guid sceneId)
    {
        _ = Plugin.Framework.RunOnTick(() =>
        {
            if (SceneReading.IsStaleResult(version, _loadVersion, sceneId, _sceneId ?? Guid.Empty, IsOpen))
                return;

            _loading = false;
            _error = null; // le chargement a réussi : effacer l'erreur éventuelle
        });
    }

    // ---------------------------------------------------------------- Filtre

    private List<SceneDisplayRow> FilteredRows()
    {
        if (_filterDataVersion != _dataVersion || _filterQuery != _searchQuery || _filterShowHidden != _showHidden)
        {
            var visible = _showHidden ? _allRows : _allRows.Where(r => !r.IsHidden).ToList();
            _filteredRows = SceneReading.FilterRows(visible, _searchQuery);
            _filterDataVersion = _dataVersion;
            _filterQuery = _searchQuery;
            _filterShowHidden = _showHidden;
            _rowsVersion++;
        }
        return _filteredRows;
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
}
