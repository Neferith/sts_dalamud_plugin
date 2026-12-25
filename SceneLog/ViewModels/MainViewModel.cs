using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Services;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Services;
using SceneLog.Windows;
using System;
using System.Collections.Generic;

namespace SceneLog.ViewModels;

/// <summary>Onglets de la fenêtre principale.</summary>
public enum MainTab
{
    /// <summary>Formulaire et scène en cours.</summary>
    Recording,

    /// <summary>Bibliothèque des scènes.</summary>
    Library,

    /// <summary>Réglages du plugin.</summary>
    Settings,
}

/// <summary>
/// État et actions communes à la fenêtre principale : onglets, erreurs, bandeau
/// et rappel. Le bandeau lit uniquement l'instantané de RecordingViewModel.
/// </summary>
public sealed class MainViewModel
{
    private readonly IPauseSceneUseCase _pauseScene;
    private readonly IResumeSceneUseCase _resumeScene;
    private readonly IStopSceneUseCase _stopScene;
    private readonly RecordingViewModel _recording;
    private readonly LibraryStore _libraryStore;
    private readonly IUiOperations _uiOperations;
    private readonly IWriteStatus _writeStatus;
    private readonly ISettingsStore _settingsStore;
    private readonly IWindowNavigator _navigator;
    private readonly TimeProvider _timeProvider;
    private readonly string? _startupWarning;

    /// <summary>Initialise le view model avec ses dépendances.</summary>
    public MainViewModel(
        IPauseSceneUseCase pauseScene,
        IResumeSceneUseCase resumeScene,
        IStopSceneUseCase stopScene,
        RecordingViewModel recording,
        LibraryStore libraryStore,
        IUiOperations uiOperations,
        IWriteStatus writeStatus,
        ISettingsStore settingsStore,
        IWindowNavigator navigator,
        TimeProvider timeProvider,
        string? startupWarning)
    {
        _pauseScene = pauseScene;
        _resumeScene = resumeScene;
        _stopScene = stopScene;
        _recording = recording;
        _libraryStore = libraryStore;
        _uiOperations = uiOperations;
        _writeStatus = writeStatus;
        _settingsStore = settingsStore;
        _navigator = navigator;
        _timeProvider = timeProvider;
        _startupWarning = startupWarning;
    }

    /// <summary>Onglet couramment affiché.</summary>
    public MainTab Tab { get; private set; } = MainTab.Recording;

    /// <summary>Change d'onglet ; ouvrir la bibliothèque recharge sa liste.</summary>
    public void SelectTab(MainTab tab)
    {
        Tab = tab;
        if (tab == MainTab.Library)
            _libraryStore.Reload();
    }

    /// <summary>
    /// Erreurs affichées, dans l'ordre : commande, écriture, démarrage, bibliothèque.
    /// </summary>
    public IReadOnlyList<string> Errors
    {
        get
        {
            var errors = new List<string>(4);
            if (!string.IsNullOrEmpty(_uiOperations.LastError))
                errors.Add(_uiOperations.LastError);
            if (!string.IsNullOrEmpty(_writeStatus.LastError))
                errors.Add(_writeStatus.LastError);
            if (!string.IsNullOrEmpty(_startupWarning))
                errors.Add(_startupWarning);
            if (!string.IsNullOrEmpty(_libraryStore.Error))
                errors.Add(_libraryStore.Error);
            return errors;
        }
    }

    private Scene? BannerScene
    {
        get
        {
            var activeId = _recording.ActiveSceneId;
            var scene = _recording.CurrentScene;
            return activeId is not null && scene?.Id == activeId ? scene : null;
        }
    }

    /// <summary>Une scène active correspond à l'instantané courant.</summary>
    public bool HasBanner => BannerScene is not null;

    /// <summary>Texte du bandeau, vide s'il n'y a pas de scène active.</summary>
    public string BannerText
    {
        get
        {
            var scene = BannerScene;
            return scene is null
                ? string.Empty
                : MainWindowModel.BannerText(
                    _recording.State,
                    scene,
                    SceneLogFormat.Elapsed(scene, _timeProvider));
        }
    }

    /// <summary>La scène active est en pause.</summary>
    public bool IsPaused => _recording.State == RecorderState.Paused;

    /// <summary>Une opération UI est en cours.</summary>
    public bool IsBusy => _uiOperations.InProgress;

    /// <summary>Met la scène active en pause.</summary>
    public void Pause() => _uiOperations.Run(() => _pauseScene.ExecuteAsync());

    /// <summary>Reprend la scène active.</summary>
    public void Resume() => _uiOperations.Run(() => _resumeScene.ExecuteAsync());

    /// <summary>Arrête la scène et recharge la bibliothèque après un succès.</summary>
    public void Stop()
        => _uiOperations.Run(() => _stopScene.ExecuteAsync(), _libraryStore.Reload);

    /// <summary>Ouvre la lecture de la scène active, si elle existe.</summary>
    public void OpenReader()
    {
        var scene = BannerScene;
        if (scene is not null)
            _navigator.OpenSceneReader(scene.Id, scene.Title);
    }

    /// <summary>Ouvre l'export de la scène active, si elle existe.</summary>
    public void OpenExport()
    {
        var scene = BannerScene;
        if (scene is not null)
            _navigator.OpenSceneExport(scene.Id, scene.Title);
    }

    /// <summary>Le rappel de première scène est affiché.</summary>
    public bool IsReminderVisible { get; private set; }

    /// <summary>
    /// Affiche le rappel s'il n'a jamais été fermé et indique si la fenêtre doit
    /// être ouverte. Ne le note pas comme vu à cette étape.
    /// </summary>
    public bool ShowReminderIfNeeded()
    {
        if (_settingsStore.Settings.ReminderSeen)
            return false;

        IsReminderVisible = true;
        return true;
    }

    /// <summary>Ferme le rappel, le note comme vu et sauvegarde les réglages.</summary>
    public void DismissReminder()
    {
        IsReminderVisible = false;
        _settingsStore.Settings.ReminderSeen = true;
        _settingsStore.Save();
    }
}
