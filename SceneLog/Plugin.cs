using Dalamud.Game.Command;
using Dalamud.Game.Text;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SceneLog.Chat;
using SceneLog.Di;
using SceneLog.Domain.Capture;
using SceneLog.Platform;
using SceneLog.Resources;
using SceneLog.Services;
using SceneLog.ViewModels;
using SceneLog.Windows;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog;

/// <summary>
/// Point d'entrée Dalamud : crée le conteneur et les fenêtres, branche les
/// événements et libère tout. Aucun repository, use case ou service n'est exposé.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CmdMain = "/scenelog";

    [PluginService] private static IDalamudPluginInterface PluginInterface { get; set; } = null!;
    [PluginService] private static ICommandManager CommandManager { get; set; } = null!;
    [PluginService] private static IChatGui ChatGui { get; set; } = null!;
    [PluginService] private static IPlayerState PlayerState { get; set; } = null!;
    [PluginService] private static IClientState ClientState { get; set; } = null!;
    [PluginService] private static IDataManager DataManager { get; set; } = null!;
    [PluginService] private static IDtrBar DtrBar { get; set; } = null!;
    [PluginService] private static IFramework Framework { get; set; } = null!;
    [PluginService] private static IPluginLog Log { get; set; } = null!;
    [PluginService] private static IObjectTable ObjectTable { get; set; } = null!;
    [PluginService] private static IPartyList PartyList { get; set; } = null!;

    private readonly WindowSystem _windowSystem = new("SceneLog");
    private readonly MainDiContainer _container;
    private readonly MainWindow _mainWindow;
    private readonly SceneWindow _sceneWindow;
    private readonly ExportWindow _exportWindow;
    private readonly FileDialogManager _fileDialogManager;

    // Références capturées au démarrage : Dispose ne doit créer aucune instance.
    private readonly SceneRecorder _recorder;
    private readonly SceneWriter _writer;
    private readonly ChatCaptureService _captureService;
    private readonly DalamudGameContext _gameContext;
    private readonly IUiOperations _uiOperations;
    private readonly WindowNavigator _navigator;
    private readonly ChatCommandHandler _commandHandler;
    private readonly DtrIndicator _dtrIndicator;
    private readonly RecordingViewModel _recordingViewModel;
    private readonly LibraryStore _libraryStore;
    private readonly MainViewModel _mainViewModel;

    private Configuration Configuration { get; }

    /// <summary>Initialise le plugin : conteneur, fenêtres, commandes, événements.</summary>
    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        var startupWarning = ValidateChannelNames();

        _container = new MainDiContainer(
            PluginInterface, ChatGui, PlayerState, ClientState, DataManager,
            DtrBar, Framework, Log, ObjectTable, PartyList, Configuration, startupWarning);

        _recorder = _container.MakeRecorder();
        _writer = _container.MakeWriter();
        _gameContext = _container.MakeGameContext();
        _captureService = _container.MakeCaptureService();
        _uiOperations = _container.MakeUiOperations();
        _navigator = _container.MakeWindowNavigator();
        _commandHandler = _container.MakeChatCommandHandler();
        _dtrIndicator = _container.MakeDtrIndicator();
        _fileDialogManager = _container.MakeFileDialogManager();
        _recordingViewModel = _container.MakeRecordingViewModel();
        _libraryStore = _container.MakeLibraryStore();
        _mainViewModel = _container.MakeMainViewModel();

        _mainWindow = new MainWindow(
            _mainViewModel,
            _recordingViewModel,
            _container.MakeParticipantsViewModel(),
            _container.MakeLibraryViewModel(),
            _container.MakeSettingsViewModel());
        _sceneWindow = new SceneWindow(_container);
        _exportWindow = new ExportWindow(_container, _container.MakeExportSession(), _fileDialogManager);
        _navigator.Attach(_mainWindow, _sceneWindow, _exportWindow);
        _windowSystem.AddWindow(_mainWindow);
        _windowSystem.AddWindow(_sceneWindow);
        _windowSystem.AddWindow(_exportWindow);

        CommandManager.AddHandler(CmdMain, new CommandInfo(_commandHandler.HandleCommand)
        {
            HelpMessage = Strings.CommandHelp,
        });

        _uiOperations.Failed += OpenMainWindow;
        _commandHandler.SceneStarted += NotifySceneStarted;
        _recordingViewModel.SceneStarted += NotifySceneStarted;
        _commandHandler.SceneStopped += ReloadLibraryIfOpen;

        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Ordre imposé : arrêter la capture, retirer l'interface et les abonnements,
    /// mettre en file la scène active, puis libérer le writer. Aucune instance n'est
    /// créée ici : toutes les références ont été capturées au démarrage.
    /// </remarks>
    public void Dispose()
    {
        // 1. Arrêter de recevoir les messages.
        _captureService.Dispose();

        // 2. Retirer l'interface, les commandes et les abonnements.
        _dtrIndicator.Dispose();
        _recordingViewModel.SceneStarted -= NotifySceneStarted;
        _recordingViewModel.Dispose();
        _gameContext.Dispose();
        _uiOperations.Failed -= OpenMainWindow;
        _commandHandler.SceneStarted -= NotifySceneStarted;
        _commandHandler.SceneStopped -= ReloadLibraryIfOpen;
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        CommandManager.RemoveHandler(CmdMain);
        _windowSystem.RemoveAllWindows();
        _sceneWindow.Dispose();
        _exportWindow.Dispose();

        // 3. Métadonnées de la scène active en file, avant la fermeture du writer.
        if (_recorder.ActiveSceneId is not null && _recorder.CurrentScene is { } active)
            _writer.EnqueueScene(active);

        // 4. Dernier flush du writer (3 s maximum).
        _writer.Dispose();
    }

    /// <summary>Calcule et journalise l'avertissement sur les canaux inconnus.</summary>
    private string? ValidateChannelNames()
    {
        var existing = new HashSet<string>(Enum.GetNames(typeof(XivChatType)));
        var missing = ChatMessageMapper.KnownChannelNames.Where(n => !existing.Contains(n)).ToList();
        if (missing.Count == 0)
            return null;

        var warning = $"{Strings.UnknownChannelsWarning} {string.Join(", ", missing)}";
        Log.Warning("[SceneLog] {0}", warning);
        return warning;
    }

    /// <summary>Recharge si nécessaire puis ouvre la fenêtre pour le rappel.</summary>
    private void NotifySceneStarted()
    {
        ReloadLibraryIfOpen();
        if (_mainViewModel.ShowReminderIfNeeded())
            _navigator.OpenMainWindow();
    }

    /// <summary>Recharge la bibliothèque si la fenêtre principale est ouverte.</summary>
    private void ReloadLibraryIfOpen()
    {
        if (_mainWindow.IsOpen)
            _libraryStore.Reload();
    }

    private void DrawUi()
    {
        _windowSystem.Draw();
        // Draw() du dialogue à chaque image, même pendant le choix d'un fichier.
        _fileDialogManager.Draw();
    }

    private void ToggleMainUi() => _navigator.ToggleMainWindow();

    private void OpenSettings() => _navigator.OpenSettings();

    private void OpenMainWindow() => _navigator.OpenMainWindow();
}
