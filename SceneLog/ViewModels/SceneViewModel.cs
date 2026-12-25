using SceneLog.Domain.Capture;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Resources;
using SceneLog.Services;
using SceneLog.Windows;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SceneLog.ViewModels;

/// <summary>
/// View model de la vue lecture pour UNE scène. Une nouvelle instance est créée à
/// chaque ouverture ; les continuations d'une instance libérée sont ignorées.
/// Porte les chargements, modifications, recalculs, le filtre et les brouillons
/// d'alias. Le coordinateur conserve l'orchestration pure des versions et des données.
/// Aucun type Dalamud ni ImGui : le travail en arrière-plan revient par IMainThread
/// et l'état n'est modifié que sur le fil du jeu.
/// </summary>
public sealed class SceneViewModel : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);

    private readonly Guid _sceneId;
    private readonly string _sceneTitle;
    private readonly ISceneReader _reader;
    private readonly IUpdateSceneReadingUseCase _updateSceneReading;
    private readonly IActiveScene _activeScene;
    private readonly IWindowNavigator _navigator;
    private readonly IMainThread _mainThread;
    private readonly ISceneLogLogger _logger;
    private readonly TimeProvider _timeProvider;
    private readonly SceneViewCoordinator _coordinator = new();

    private bool _disposed;
    private bool _started;
    private bool _isCurrentScene;
    private bool _loading;
    private bool _recalcInProgress;
    private string? _loadError;
    private string? _modError;
    private DateTimeOffset _lastRefreshUtc;
    private bool _finalRefreshPending;
    private int _modificationsInProgress;

    private List<SceneDisplayRow> _filteredRows = [];
    private int _rowsVersion;
    private int _filterRowsVersion = -1;
    private string? _filterQuery;
    private bool _filterShowHidden;

    private readonly Dictionary<string, string> _aliasDrafts = new();
    private List<SceneChannel> _presentChannels = [];
    private int _channelsVersion = -1;
    private AliasReplacer? _replacer;
    private int _replacerVersion = -1;

    /// <summary>Initialise le view model. Ne lance aucune lecture : <see cref="Start"/> le fait.</summary>
    public SceneViewModel(
        Guid sceneId,
        string title,
        ISceneReader reader,
        IUpdateSceneReadingUseCase updateSceneReading,
        IActiveScene activeScene,
        IWindowNavigator navigator,
        IMainThread mainThread,
        ISceneLogLogger logger,
        TimeProvider timeProvider)
    {
        _sceneId = sceneId;
        _sceneTitle = title;
        _reader = reader;
        _updateSceneReading = updateSceneReading;
        _activeScene = activeScene;
        _navigator = navigator;
        _mainThread = mainThread;
        _logger = logger;
        _timeProvider = timeProvider;

        _coordinator.OpenScene(sceneId);
        _isCurrentScene = activeScene.ActiveSceneId == sceneId;
        _lastRefreshUtc = timeProvider.GetUtcNow();
        _rowsVersion++;
    }

    /// <summary>Titre de la scène, alias appliqués.</summary>
    public string Title => Replacer().Apply(_coordinator.Scene?.Title ?? _sceneTitle, null);

    /// <summary>Date, lieu et nombre de lignes, alias appliqués, avec le tag de scène active.</summary>
    public string Subtitle
    {
        get
        {
            var parts = new List<string>();
            if (_coordinator.Scene is { } scene)
            {
                var local = TimeZoneInfo.ConvertTime(scene.StartedAt, TimeZoneInfo.Local);
                parts.Add(local.ToString("dd/MM/yyyy"));
                if (!string.IsNullOrWhiteSpace(scene.Place))
                    parts.Add(Replacer().Apply(scene.Place, null));
                parts.Add(MainWindowModel.CountLabel(scene.EntryCount, Strings.LineSingular, Strings.LinePlural));
            }

            var subtitle = string.Join(", ", parts);
            if (_isCurrentScene)
                subtitle = subtitle.Length > 0 ? $"{subtitle} {Strings.CurrentSceneTag}" : Strings.CurrentSceneTag;
            return subtitle;
        }
    }

    /// <summary>La scène affichée est celle qui est en cours d'enregistrement.</summary>
    public bool IsCurrentScene => _isCurrentScene;

    /// <summary>Métadonnées de la scène affichée, null tant qu'elles ne sont pas chargées.</summary>
    public Scene? Scene => _coordinator.Scene;

    /// <summary>Lignes filtrées selon la recherche et la bascule des lignes masquées.</summary>
    public List<SceneDisplayRow> VisibleRows => FilteredRows();

    /// <summary>Version des lignes filtrées, pour les caches graphiques.</summary>
    public int RowsVersion => _rowsVersion;

    /// <summary>Nombre de lignes masquées dans le dernier recalcul.</summary>
    public int HiddenCount => SceneReading.CountHidden(_coordinator.Rows);

    /// <summary>Canaux présents dans les entrées, PlaceChange exclu.</summary>
    public IReadOnlyList<SceneChannel> PresentChannels => GetPresentChannels();

    /// <summary>Nombre de lignes illisibles rencontrées pendant les lectures.</summary>
    public int IgnoredLines => _coordinator.IgnoredLines;

    /// <summary>Erreur de chargement ou de recalcul, mémorisée jusqu'au prochain succès.</summary>
    public string? LoadError => _loadError;

    /// <summary>Erreur de modification, distincte de l'erreur de chargement.</summary>
    public string? ModificationError => _modError;

    /// <summary>Un chargement OU un recalcul est en cours.</summary>
    public bool IsLoading => _loading || _recalcInProgress;

    /// <summary>Une modification est en cours.</summary>
    public bool IsBusy => _modificationsInProgress > 0;

    /// <summary>Recherche dans le texte affiché.</summary>
    public string SearchQuery { get; set; } = "";

    /// <summary>Affiche aussi les lignes masquées.</summary>
    public bool ShowHidden { get; set; }

    /// <summary>Le recalcul appliqué demande à la vue de suivre le bas.</summary>
    public bool ScrollToBottomRequested { get; private set; }

    /// <summary>Lance le premier chargement. À appeler une fois après la construction.</summary>
    public void Start()
    {
        if (_disposed || _started)
            return;
        _started = true;
        StartLoad(incremental: false, followBottom: _isCurrentScene);
    }

    /// <summary>
    /// Fait avancer les rafraîchissements à chaque image : fin de scène, dernier
    /// rafraîchissement puis rafraîchissement de la scène active au plus une fois par seconde.
    /// Ne fait rien si aucun rafraîchissement n'est dû.
    /// </summary>
    public void Update()
    {
        if (_disposed || !_started)
            return;

        var isCurrentNow = _activeScene.ActiveSceneId == _sceneId;
        if (_isCurrentScene && !isCurrentNow)
            _finalRefreshPending = true;
        _isCurrentScene = isCurrentNow;

        var now = _timeProvider.GetUtcNow();
        if (_finalRefreshPending && !_loading)
        {
            _finalRefreshPending = false;
            _lastRefreshUtc = now;
            StartLoad(incremental: true, followBottom: true);
        }
        else if (_isCurrentScene && !_loading && now - _lastRefreshUtc >= RefreshInterval)
        {
            _lastRefreshUtc = now;
            StartLoad(incremental: true, followBottom: true);
        }
    }

    /// <summary>Masque tous les Ids sources d'une ligne, y compris une ligne recollée.</summary>
    public void HideLines(IReadOnlyList<int> ids)
        => RunModification(scene => SceneReadingModifiers.SetOverride(scene, ids, EntryOverride.Hide));

    /// <summary>Affiche tous les Ids sources d'une ligne.</summary>
    public void ShowLines(IReadOnlyList<int> ids)
        => RunModification(scene => SceneReadingModifiers.SetOverride(scene, ids, EntryOverride.Show));

    /// <summary>Retire les choix manuels de tous les Ids sources d'une ligne.</summary>
    public void ResetLines(IReadOnlyList<int> ids)
        => RunModification(scene => SceneReadingModifiers.RemoveOverrides(scene, ids));

    /// <summary>Affiche ou masque une personne dans cette scène.</summary>
    public void SetPersonVisible(string speakerKey, bool visible)
        => RunModification(scene => SceneReadingModifiers.SetExcludedSpeaker(scene, speakerKey, !visible));

    /// <summary>Affiche ou masque un canal dans cette scène.</summary>
    public void SetChannelVisible(SceneChannel channel, bool visible)
        => RunModification(scene => SceneReadingModifiers.SetExcludedChannel(scene, channel, !visible));

    /// <summary>Définit l'option de conservation des jets.</summary>
    public void SetKeepRolls(bool keep)
        => RunModification(scene => SceneReadingModifiers.SetKeepRolls(scene, keep));

    /// <summary>Définit l'option de nettoyage des parenthèses simples.</summary>
    public void SetCleanSimpleParentheses(bool clean)
        => RunModification(scene => SceneReadingModifiers.SetCleanSimpleParentheses(scene, clean));

    /// <summary>Conserve le brouillon d'alias pendant la frappe.</summary>
    public void SetAliasDraft(string speakerKey, string value)
    {
        if (_disposed)
            return;
        _aliasDrafts[speakerKey] = value;
    }

    /// <summary>Retourne le brouillon s'il existe, sinon la valeur sauvegardée fournie.</summary>
    public string GetAliasDraft(string speakerKey, string saved)
        => _aliasDrafts.TryGetValue(speakerKey, out var draft) ? draft : saved;

    /// <summary>Indique si un brouillon d'alias est conservé pour cette personne.</summary>
    public bool HasAliasDraft(string speakerKey) => _aliasDrafts.ContainsKey(speakerKey);

    /// <summary>
    /// Enregistre un alias. Une valeur inchangée retire seulement le brouillon ;
    /// sinon le brouillon est conservé jusqu'au succès de la modification.
    /// </summary>
    public void SaveAlias(string speakerKey, string value)
    {
        if (_disposed)
            return;

        var saved = _coordinator.Scene is not null
            && _coordinator.Scene.Aliases.TryGetValue(speakerKey, out var alias)
            ? alias
            : "";
        if (value == saved)
        {
            _aliasDrafts.Remove(speakerKey);
            return;
        }

        RunModification(scene => SceneReadingModifiers.SetAlias(scene, speakerKey, value), speakerKey);
    }

    /// <summary>Supprime le brouillon d'alias sans rien enregistrer.</summary>
    public void CancelAliasDraft(string speakerKey)
    {
        if (_disposed)
            return;
        _aliasDrafts.Remove(speakerKey);
    }

    /// <summary>Ouvre l'export de cette scène avec le titre initial.</summary>
    public void OpenExport()
    {
        if (_disposed)
            return;
        _navigator.OpenSceneExport(_sceneId, _sceneTitle);
    }

    /// <summary>Compose le texte affiché d'une ligne, alias compris.</summary>
    public RowDisplayText FormatRow(SceneDisplayRow row)
        => SceneRowText.Format(_coordinator.Scene ?? new Scene(), row, Replacer());

    /// <summary>Acquitte la demande de suivi du bas après le dessin des lignes.</summary>
    public void AcknowledgeScroll()
    {
        if (_disposed)
            return;
        ScrollToBottomRequested = false;
    }

    /// <summary>
    /// Libère le view model. Les actions postées ensuite sont ignorées ; une modification
    /// déjà lancée continue néanmoins son exécution dans le use case.
    /// </summary>
    public void Dispose() => _disposed = true;

    private static string SceneSuffix(Exception ex)
        => SceneException.GetSceneId(ex) is { } sceneId ? $" (scène {sceneId})" : string.Empty;

    private void StartLoad(bool incremental, bool followBottom)
    {
        if (_disposed)
            return;

        var ticket = _coordinator.BeginLoad(incremental);
        _loading = true;
        if (!incremental)
            _loadError = null;

        _ = Task.Run(async () =>
        {
            try
            {
                var read = await _reader.ReadAsync(_sceneId, ticket.Offset);
                _mainThread.Post(() => ApplyLoad(ticket, read, followBottom));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"[SceneLog] Échec du chargement de la vue lecture (textes des messages non journalisés){SceneSuffix(ex)}.");
                _mainThread.Post(() => TryApplyLoadError(ticket, ex.Message));
            }
        });
    }

    private void ApplyLoad(LoadTicket ticket, SceneReadResult read, bool followBottom)
    {
        if (_disposed)
            return;

        if (read.Scene is null)
        {
            TryApplyLoadError(ticket, Strings.SceneNotFoundError);
            return;
        }

        var apply = _coordinator.TryCompleteLoad(
            ticket, _sceneId, read.Page, read.Pending, read.Scene, out var recalc);
        switch (apply)
        {
            case LoadApply.Stale:
                if (ticket.Version == _coordinator.LoadVersion)
                    _loading = false;
                break;
            case LoadApply.NothingNew:
                _loading = false;
                _loadError = null;
                break;
            case LoadApply.Applied:
                _loading = false;
                _loadError = null;
                if (followBottom)
                    _coordinator.RequestFollowBottom();
                if (recalc is not null)
                    StartRecalc(recalc);
                break;
        }
    }

    private void TryApplyLoadError(LoadTicket ticket, string message)
    {
        if (_disposed)
            return;

        if (ticket.Version != _coordinator.LoadVersion || _sceneId != _coordinator.SceneId)
        {
            if (ticket.Version == _coordinator.LoadVersion)
                _loading = false;
            return;
        }

        _loadError = message;
        _loading = false;
    }

    private void StartRecalc(RecalcRequest request)
    {
        if (_disposed)
            return;

        _recalcInProgress = true;
        _ = Task.Run(() =>
        {
            try
            {
                var cleaned = SceneCleaner.Clean(request.Scene, request.Entries);
                var rows = SceneReading.BuildRows(request.Scene, cleaned, request.Entries, showHidden: true);
                _mainThread.Post(() => ApplyRecalc(request, rows));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"[SceneLog] Échec du recalcul de la vue lecture (textes des messages non journalisés){SceneSuffix(ex)}.");
                _mainThread.Post(() => ApplyRecalcError(request, ex));
            }
        });
    }

    private void ApplyRecalc(RecalcRequest request, IReadOnlyList<SceneDisplayRow> rows)
    {
        if (_disposed)
            return;

        if (_coordinator.TryCompleteRecalc(request, rows, out var followBottom))
        {
            _recalcInProgress = false;
            _loadError = null;
            if (followBottom)
                ScrollToBottomRequested = true;
        }
        else if (request.Version == _coordinator.RecalcVersion)
        {
            _recalcInProgress = false;
        }
    }

    private void ApplyRecalcError(RecalcRequest request, Exception ex)
    {
        if (_disposed)
            return;

        if (request.Version == _coordinator.RecalcVersion && request.SceneId == _coordinator.SceneId)
        {
            _loadError = ex.Message;
            _recalcInProgress = false;
        }
    }

    private void RunModification(Action<Scene> update, string? aliasKeyClearedOnSuccess = null)
    {
        if (_disposed)
            return;

        var modVersion = _coordinator.BeginModification();
        _modificationsInProgress++;
        _ = Task.Run(async () =>
        {
            try
            {
                var updated = await _updateSceneReading.ExecuteAsync(_sceneId, update);
                _mainThread.Post(() => ApplyModification(modVersion, updated, aliasKeyClearedOnSuccess));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"[SceneLog] Échec d'une modification de lecture (textes des messages non journalisés){SceneSuffix(ex)}.");
                _mainThread.Post(() => ApplyModificationError(modVersion, ex));
            }
        });
    }

    private void ApplyModification(int modVersion, Scene updated, string? aliasKeyClearedOnSuccess)
    {
        if (_disposed)
            return;

        _modificationsInProgress--;
        if (_coordinator.TryCompleteModification(modVersion, _sceneId, updated, out var recalc))
        {
            _modError = null;
            if (aliasKeyClearedOnSuccess is not null)
                _aliasDrafts.Remove(aliasKeyClearedOnSuccess);
            if (recalc is not null)
                StartRecalc(recalc);
        }
    }

    private void ApplyModificationError(int modVersion, Exception ex)
    {
        if (_disposed)
            return;

        _modificationsInProgress--;
        if (modVersion == _coordinator.ModificationVersion && _sceneId == _coordinator.SceneId)
            _modError = ex.Message;
    }

    private List<SceneDisplayRow> FilteredRows()
    {
        var rowsVersion = _coordinator.RowsVersion;
        if (_filterRowsVersion != rowsVersion || _filterQuery != SearchQuery || _filterShowHidden != ShowHidden)
        {
            var all = _coordinator.Rows;
            IReadOnlyList<SceneDisplayRow> visible = ShowHidden
                ? all
                : all.Where(row => !row.IsHidden).ToList();
            var scene = _coordinator.Scene ?? new Scene();
            var replacer = Replacer();
            _filteredRows = SceneReading.FilterRows(
                visible, SearchQuery, row => SceneRowText.Format(scene, row, replacer).Text);
            _filterRowsVersion = rowsVersion;
            _filterQuery = SearchQuery;
            _filterShowHidden = ShowHidden;
            _rowsVersion++;
        }
        return _filteredRows;
    }

    private AliasReplacer Replacer()
    {
        var version = _coordinator.RowsVersion;
        if (_replacer is null || _replacerVersion != version)
        {
            var scene = _coordinator.Scene ?? new Scene();
            var known = new List<Speaker>();
            known.AddRange(scene.Speakers);
            known.AddRange(scene.SelectedParticipants);
            foreach (var row in _coordinator.Rows)
            {
                if (row.Speaker is not null)
                    known.Add(row.Speaker);
            }
            _replacer = new AliasReplacer(scene, known, includeWorld: false);
            _replacerVersion = version;
        }
        return _replacer;
    }

    private IReadOnlyList<SceneChannel> GetPresentChannels()
    {
        if (_channelsVersion != _coordinator.EntriesVersion)
        {
            _presentChannels = _coordinator.Entries.Select(entry => entry.Channel).Distinct()
                .Where(channel => channel != SceneChannel.PlaceChange)
                .OrderBy(channel => channel)
                .ToList();
            _channelsVersion = _coordinator.EntriesVersion;
        }
        return _presentChannels;
    }
}
