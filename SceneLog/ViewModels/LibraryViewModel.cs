using SceneLog.Domain.Capture;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.UseCases;
using SceneLog.Resources;
using SceneLog.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.ViewModels;

/// <summary>
/// Bibliothèque affichée : filtre et cache, instantané des blocages et actions.
/// Le chargement reste porté par <see cref="LibraryStore"/>. Update() est appelé
/// seulement quand l'onglet est visible.
/// </summary>
public sealed class LibraryViewModel
{
    private readonly LibraryStore _libraryStore;
    private readonly IRenameSceneUseCase _renameScene;
    private readonly IDeleteSceneUseCase _deleteScene;
    private readonly IRecordingStatus _recordingStatus;
    private readonly IUiOperations _uiOperations;
    private readonly IWindowNavigator _navigator;
    private readonly TimeProvider _timeProvider;

    private IReadOnlyList<Scene> _filtered = [];
    private IReadOnlyList<Scene>? _filterSource;
    private string? _filterQuery;
    private LibraryDatePreset _filterPreset;
    private DateTime _filterDay;
    private Guid? _activeSceneId;
    private IReadOnlySet<Guid> _pendingSceneIds = new HashSet<Guid>();

    /// <summary>Initialise le view model avec ses dépendances.</summary>
    public LibraryViewModel(
        LibraryStore libraryStore,
        IRenameSceneUseCase renameScene,
        IDeleteSceneUseCase deleteScene,
        IRecordingStatus recordingStatus,
        IUiOperations uiOperations,
        IWindowNavigator navigator,
        TimeProvider timeProvider)
    {
        _libraryStore = libraryStore;
        _renameScene = renameScene;
        _deleteScene = deleteScene;
        _recordingStatus = recordingStatus;
        _uiOperations = uiOperations;
        _navigator = navigator;
        _timeProvider = timeProvider;
    }

    /// <summary>Recherche dans le titre, le lieu et les participants.</summary>
    public string SearchQuery { get; set; } = string.Empty;

    /// <summary>Période affichée.</summary>
    public LibraryDatePreset DatePreset { get; set; } = LibraryDatePreset.All;

    /// <summary>
    /// Scènes filtrées. Le résultat est recalculé seulement si la liste, la recherche,
    /// la période ou le jour local change.
    /// </summary>
    public IReadOnlyList<Scene> VisibleScenes
    {
        get
        {
            var today = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), TimeZoneInfo.Local).Date;
            if (!ReferenceEquals(_filterSource, _libraryStore.Scenes)
                || _filterQuery != SearchQuery
                || _filterPreset != DatePreset
                || _filterDay != today)
            {
                _filtered = SceneLibraryFilter.Apply(
                    _libraryStore.Scenes, SearchQuery, DatePreset, _timeProvider, TimeZoneInfo.Local);
                _filterSource = _libraryStore.Scenes;
                _filterQuery = SearchQuery;
                _filterPreset = DatePreset;
                _filterDay = today;
            }

            return _filtered;
        }
    }

    /// <summary>Scènes lisibles courantes, notamment pour le texte de confirmation.</summary>
    public IReadOnlyList<Scene> Scenes => _libraryStore.Scenes;

    /// <summary>Dossiers dont le scene.json est illisible.</summary>
    public IReadOnlyList<UnreadableScene> Unreadable => _libraryStore.Unreadable;

    /// <summary>Un rechargement est en cours.</summary>
    public bool IsLoading => _libraryStore.IsLoading;

    /// <summary>Une opération UI est en cours.</summary>
    public bool IsBusy => _uiOperations.InProgress;

    /// <summary>Lit une fois par image la scène active et les entrées en attente.</summary>
    public void Update()
    {
        _activeSceneId = _recordingStatus.ActiveSceneId;
        _pendingSceneIds = _recordingStatus.PendingSceneIds;
    }

    /// <summary>Indique si la scène est active dans l'instantané courant.</summary>
    public bool IsActive(Guid sceneId) => _activeSceneId == sceneId;

    /// <summary>
    /// Motif de blocage : opération occupée, scène active, puis entrées en attente.
    /// Null si l'action est disponible.
    /// </summary>
    public string? BlockedReason(Guid sceneId)
    {
        if (IsBusy)
            return Strings.BlockedBusy;
        if (IsActive(sceneId))
            return Strings.BlockedActiveScene;
        if (_pendingSceneIds.Contains(sceneId))
            return Strings.BlockedPendingEntries;
        return null;
    }

    /// <summary>Recharge la bibliothèque partagée.</summary>
    public void Reload() => _libraryStore.Reload();

    /// <summary>Renomme une scène et recharge seulement après un succès.</summary>
    public void Rename(Guid sceneId, string title, string place)
        => _uiOperations.Run(
            () => _renameScene.ExecuteAsync(sceneId, title, place),
            _libraryStore.Reload);

    /// <summary>Supprime une scène et recharge seulement après un succès.</summary>
    public void Delete(Guid sceneId)
        => _uiOperations.Run(() => _deleteScene.ExecuteAsync(sceneId), _libraryStore.Reload);

    /// <summary>Ouvre la lecture d'une scène.</summary>
    public void OpenReader(Guid sceneId, string title)
        => _navigator.OpenSceneReader(sceneId, title);

    /// <summary>Ouvre l'export d'une scène.</summary>
    public void OpenExport(Guid sceneId, string title)
        => _navigator.OpenSceneExport(sceneId, title);
}
