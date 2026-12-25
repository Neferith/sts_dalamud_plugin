using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Services;
using SceneLog.Windows;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.ViewModels;

/// <summary>
/// Formulaire et actions d'enregistrement pour une instance partagée. Update()
/// conserve une copie de la scène par image pour le formulaire et le bandeau.
/// Le view model s'abonne lui-même aux changements de lieu et se désabonne dans
/// Dispose().
/// </summary>
public sealed class RecordingViewModel : IDisposable
{
    private readonly IStartSceneUseCase _startScene;
    private readonly IResumeInterruptedSceneUseCase _resumeInterrupted;
    private readonly IFinishInterruptedSceneUseCase _finishInterrupted;
    private readonly IRecordingStatus _recordingStatus;
    private readonly LibraryStore _libraryStore;
    private readonly ParticipantsViewModel _participants;
    private readonly IUiOperations _uiOperations;
    private readonly IGameContext _gameContext;
    private readonly ISettingsStore _settingsStore;
    private readonly IWindowNavigator _navigator;

    private string _title = string.Empty;
    private string _place = string.Empty;
    private bool _placeTouched;
    private bool _includeRecent;
    private int _bufferedCount;
    private bool _disposed;

    /// <summary>Initialise le view model, préremplit le lieu et s'abonne aux zones.</summary>
    public RecordingViewModel(
        IStartSceneUseCase startScene,
        IResumeInterruptedSceneUseCase resumeInterrupted,
        IFinishInterruptedSceneUseCase finishInterrupted,
        IRecordingStatus recordingStatus,
        LibraryStore libraryStore,
        ParticipantsViewModel participants,
        IUiOperations uiOperations,
        IGameContext gameContext,
        ISettingsStore settingsStore,
        IWindowNavigator navigator)
    {
        _startScene = startScene;
        _resumeInterrupted = resumeInterrupted;
        _finishInterrupted = finishInterrupted;
        _recordingStatus = recordingStatus;
        _libraryStore = libraryStore;
        _participants = participants;
        _uiOperations = uiOperations;
        _gameContext = gameContext;
        _settingsStore = settingsStore;
        _navigator = navigator;

        _gameContext.PlaceChanged += OnPlaceChanged;
        RefreshStartPlace();
    }

    /// <summary>Levée après un démarrage réussi, sur le fil du jeu.</summary>
    public event Action? SceneStarted;

    /// <summary>Titre saisi pour la prochaine scène.</summary>
    public string Title
    {
        get => _title;
        set => _title = value;
    }

    /// <summary>Lieu saisi. Toute modification par la vue marque le lieu comme personnel.</summary>
    public string Place
    {
        get => _place;
        set
        {
            _place = value;
            _placeTouched = true;
        }
    }

    /// <summary>Inclure les messages récents du tampon au prochain démarrage.</summary>
    public bool IncludeRecent
    {
        get => _includeRecent;
        set => _includeRecent = value;
    }

    /// <summary>Nombre de messages dans le tampon, lu dans Update().</summary>
    public int BufferedCount => _bufferedCount;

    /// <summary>Durée du tampon bornée dans les réglages.</summary>
    public int BufferMinutes => _settingsStore.Settings.GetClampedBufferMinutes();

    /// <summary>Une scène active correspond à la copie courante, y compris en pause.</summary>
    public bool IsRecording => _activeSceneId is not null && _currentScene?.Id == _activeSceneId;

    /// <summary>Une opération UI est en cours.</summary>
    public bool IsBusy => _uiOperations.InProgress;

    /// <summary>Scènes interrompues lues dans LibraryStore.</summary>
    public IReadOnlyList<Scene> Interrupted => _libraryStore.Interrupted;

    /// <summary>Aucune scène active : une scène interrompue peut être reprise.</summary>
    public bool CanResumeInterrupted => _activeSceneId is null;

    /// <summary>Dernière scène terminée proposée dans le formulaire.</summary>
    public Scene? LastScene => MainWindowModel.LastFinishedScene(_libraryStore.Scenes);

    /// <summary>Copie de la scène courante conservée par Update(), pour le bandeau.</summary>
    public Scene? CurrentScene => _currentScene;

    /// <summary>Identifiant actif conservé par Update(), pour le bandeau et la bibliothèque.</summary>
    public Guid? ActiveSceneId => _activeSceneId;

    /// <summary>État de l'enregistreur conservé par Update(), pour le bandeau.</summary>
    public RecorderState State => _state;

    private Scene? _currentScene;
    private Guid? _activeSceneId;
    private RecorderState _state;

    /// <summary>
    /// Lit une fois CurrentScene et ActiveSceneId, conserve State et BufferedCount,
    /// puis désactive le rattrapage si le tampon est vide.
    /// </summary>
    public void Update()
    {
        if (_disposed)
            return;

        _currentScene = _recordingStatus.CurrentScene;
        _activeSceneId = _recordingStatus.ActiveSceneId;
        _state = _recordingStatus.State;
        _bufferedCount = _recordingStatus.BufferedCount;
        if (_bufferedCount == 0)
            _includeRecent = false;
    }

    /// <summary>À l'ouverture : reprérempli le lieu si nécessaire et recharge la bibliothèque.</summary>
    public void OnOpened()
    {
        if (_disposed)
            return;
        RefreshStartPlace();
        _libraryStore.Reload();
    }

    /// <summary>
    /// Démarre avec les valeurs capturées au clic. Après un succès seulement : titre
    /// vidé, lieu reprérempli, sélection pending réinitialisée puis SceneStarted levé.
    /// </summary>
    public void Start()
    {
        if (_disposed)
            return;

        var title = _title;
        var place = _place;
        var includeRecent = _includeRecent;
        var mode = _participants.Mode;
        var participants = _participants.Participants.ToList();
        var gamePlace = _gameContext.CachedPlace;
        var cleaning = _settingsStore.Settings.Cleaning;

        _uiOperations.Run(
            () => _startScene.ExecuteAsync(
                title, place, includeRecent, cleaning, mode, participants, gamePlace),
            () =>
            {
                if (_disposed)
                    return;

                _title = string.Empty;
                _placeTouched = false;
                RefreshStartPlace();
                _participants.ResetPending();
                SceneStarted?.Invoke();
            });
    }

    /// <summary>Reprend une scène interrompue si aucune scène n'est active, puis recharge.</summary>
    public void ResumeInterrupted(Guid sceneId)
    {
        if (_disposed || !CanResumeInterrupted)
            return;
        _uiOperations.Run(
            () => _resumeInterrupted.ExecuteAsync(sceneId),
            _libraryStore.Reload);
    }

    /// <summary>Termine une scène interrompue, puis recharge la bibliothèque après succès.</summary>
    public void FinishInterrupted(Guid sceneId)
    {
        if (_disposed)
            return;
        _uiOperations.Run(
            () => _finishInterrupted.ExecuteAsync(sceneId),
            _libraryStore.Reload);
    }

    /// <summary>Ouvre la lecture d'une scène.</summary>
    public void OpenReader(Guid sceneId, string title)
    {
        if (_disposed)
            return;
        _navigator.OpenSceneReader(sceneId, title);
    }

    /// <summary>Ouvre l'export d'une scène.</summary>
    public void OpenExport(Guid sceneId, string title)
    {
        if (_disposed)
            return;
        _navigator.OpenSceneExport(sceneId, title);
    }

    /// <summary>Désabonne le view model des changements de zone.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _gameContext.PlaceChanged -= OnPlaceChanged;
    }

    private void OnPlaceChanged() => RefreshStartPlace();

    private void RefreshStartPlace()
    {
        if (_disposed || _placeTouched)
            return;
        _place = _gameContext.GetCurrentPlace();
    }
}
