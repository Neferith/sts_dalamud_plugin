using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SceneLog.Chat;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Export;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Players;
using SceneLog.Repository;
using SceneLog.Resources;
using SceneLog.Services;
using SceneLog.ViewModels;
using SceneLog.Windows;
using System;

namespace SceneLog.Di;

/// <summary>
/// Conteneur d'injection principal : SEUL endroit où l'on fait « new » sur un
/// service, un repository, un use case ou un view model. Aucune logique ici —
/// uniquement de la création. Tous les services sont des singletons, créés à la
/// première demande (??=) et réutilisés ensuite, SAUF l'enregistreur et le writer,
/// créés explicitement à la construction : le writer lance sa boucle d'écriture
/// dans son constructeur et la capture a besoin de l'enregistreur dès le démarrage.
/// Les view models à instance unique sont des singletons (??=) ; seuls ceux créés
/// pour une scène (IViewModelFactory) sont NOUVEAUX à chaque appel.
/// Les services Dalamud et la Configuration arrivent par le constructeur.
/// </summary>
public sealed class MainDiContainer : IPluginFactory, IViewModelFactory
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly IChatGui _chatGui;
    private readonly IPlayerState _playerState;
    private readonly IClientState _clientState;
    private readonly IDataManager _dataManager;
    private readonly IDtrBar _dtrBar;
    private readonly IFramework _framework;
    private readonly IPluginLog _log;
    private readonly IObjectTable _objectTable;
    private readonly IPartyList _partyList;
    private readonly Configuration _configuration;

    private readonly SceneRecorder _recorder;
    private readonly SceneWriter _writer;

    private ISceneRepository? _repository;
    private IListScenesUseCase? _listScenes;
    private ISceneReader? _sceneReader;
    private ISceneExportWriter? _exportWriter;
    private IStartSceneUseCase? _startScene;
    private IPauseSceneUseCase? _pauseScene;
    private IResumeSceneUseCase? _resumeScene;
    private IStopSceneUseCase? _stopScene;
    private ISetBufferMinutesUseCase? _setBufferMinutes;
    private IListInterruptedScenesUseCase? _listInterruptedScenes;
    private IResumeInterruptedSceneUseCase? _resumeInterruptedScene;
    private IFinishInterruptedSceneUseCase? _finishInterruptedScene;
    private IRenameSceneUseCase? _renameScene;
    private IDeleteSceneUseCase? _deleteScene;
    private IUpdateSceneSelectionUseCase? _updateSceneSelection;
    private IUpdateSceneReadingUseCase? _updateSceneReading;
    private IPrepareSceneExportUseCase? _prepareSceneExport;
    private IMainThread? _mainThread;
    private ISceneLogLogger? _logger;
    private DalamudGameContext? _gameContext;
    private ChatCaptureService? _captureService;
    private IUiOperations? _uiOperations;
    private WindowNavigator? _navigator;
    private ChatCommandHandler? _chatCommandHandler;
    private DtrIndicator? _dtrIndicator;
    private FileDialogManager? _fileDialogManager;
    private ExportSession? _exportSession;
    private LibraryStore? _libraryStore;
    private ParticipantsViewModel? _participantsViewModel;
    private RecordingViewModel? _recordingViewModel;
    private LibraryViewModel? _libraryViewModel;
    private SettingsViewModel? _settingsViewModel;
    private MainViewModel? _mainViewModel;
    private IExportFiles? _exportFiles;
    private ISettingsStore? _settingsStore;
    private readonly string? _startupWarning;

    /// <summary>
    /// Initialise le conteneur. Crée explicitement l'enregistreur et le writer :
    /// le writer lance sa boucle d'écriture dans son constructeur, et la capture
    /// doit pouvoir enregistrer dès le démarrage.
    /// </summary>
    public MainDiContainer(
        IDalamudPluginInterface pluginInterface,
        IChatGui chatGui,
        IPlayerState playerState,
        IClientState clientState,
        IDataManager dataManager,
        IDtrBar dtrBar,
        IFramework framework,
        IPluginLog log,
        IObjectTable objectTable,
        IPartyList partyList,
        Configuration configuration,
        string? startupWarning = null)
    {
        _pluginInterface = pluginInterface;
        _chatGui = chatGui;
        _playerState = playerState;
        _clientState = clientState;
        _dataManager = dataManager;
        _dtrBar = dtrBar;
        _framework = framework;
        _log = log;
        _objectTable = objectTable;
        _partyList = partyList;
        _configuration = configuration;
        _startupWarning = startupWarning;

        _recorder = new SceneRecorder(TimeProvider.System, configuration.GetClampedBufferMinutes());
        _writer = new SceneWriter(MakeRepository(), _recorder, MakeLogger());
    }

    /// <inheritdoc/>
    public ISceneRepository MakeRepository()
        => _repository ??= new FileSceneRepository(
            _pluginInterface.ConfigDirectory.FullName,
            logger: MakeLogger());

    /// <inheritdoc/>
    public IListScenesUseCase MakeListScenes()
        => _listScenes ??= new ListScenesUseCase(MakeRepository());

    /// <inheritdoc/>
    public SceneRecorder MakeRecorder() => _recorder;

    /// <inheritdoc/>
    public SceneWriter MakeWriter() => _writer;

    /// <inheritdoc/>
    public ChatCaptureService MakeCaptureService()
        => _captureService ??= new ChatCaptureService(
            _chatGui,
            _playerState,
            MakeRecorder(),
            () => _configuration.GetEnabledChannels(),
            () => MakeGameContext().CachedPlace,
            _log);

    /// <inheritdoc/>
    public ISceneReader MakeSceneReader()
        => _sceneReader ??= new SceneSnapshotReader(MakeRepository(), MakeWriter(), MakeRecorder());

    /// <inheritdoc/>
    public ISceneExportWriter MakeExportWriter()
        => _exportWriter ??= new SceneExportWriter();

    /// <inheritdoc/>
    public IStartSceneUseCase MakeStartScene()
        => _startScene ??= new StartSceneUseCase(MakeRecorder(), MakeWriter(), TimeProvider.System, TimeZoneInfo.Local);

    /// <inheritdoc/>
    public IPauseSceneUseCase MakePauseScene()
        => _pauseScene ??= new PauseSceneUseCase(MakeRecorder(), MakeWriter());

    /// <inheritdoc/>
    public IResumeSceneUseCase MakeResumeScene()
        => _resumeScene ??= new ResumeSceneUseCase(MakeRecorder(), MakeWriter());

    /// <inheritdoc/>
    public IStopSceneUseCase MakeStopScene()
        => _stopScene ??= new StopSceneUseCase(MakeRecorder(), MakeWriter());

    /// <inheritdoc/>
    public ISetBufferMinutesUseCase MakeSetBufferMinutes()
        => _setBufferMinutes ??= new SetBufferMinutesUseCase(MakeRecorder());

    /// <inheritdoc/>
    public IListInterruptedScenesUseCase MakeListInterruptedScenes()
        => _listInterruptedScenes ??= new ListInterruptedScenesUseCase(MakeRepository(), MakeRecorder());

    /// <inheritdoc/>
    public IResumeInterruptedSceneUseCase MakeResumeInterruptedScene()
        => _resumeInterruptedScene ??= new ResumeInterruptedSceneUseCase(MakeRecorder(), MakeWriter(), MakeRepository());

    /// <inheritdoc/>
    public IFinishInterruptedSceneUseCase MakeFinishInterruptedScene()
        => _finishInterruptedScene ??= new FinishInterruptedSceneUseCase(MakeRepository(), MakeWriter(), MakeRecorder());

    /// <inheritdoc/>
    public IRenameSceneUseCase MakeRenameScene()
        => _renameScene ??= new RenameSceneUseCase(MakeRepository(), MakeWriter(), MakeRecorder());

    /// <inheritdoc/>
    public IDeleteSceneUseCase MakeDeleteScene()
        => _deleteScene ??= new DeleteSceneUseCase(MakeWriter(), MakeRecorder());

    /// <inheritdoc/>
    public IUpdateSceneSelectionUseCase MakeUpdateSceneSelection()
        => _updateSceneSelection ??= new UpdateSceneSelectionUseCase(MakeRecorder(), MakeWriter());

    /// <inheritdoc/>
    public IUpdateSceneReadingUseCase MakeUpdateSceneReading()
        => _updateSceneReading ??= new UpdateSceneReadingUseCase(MakeRepository(), MakeWriter(), MakeRecorder());

    /// <inheritdoc/>
    public IPrepareSceneExportUseCase MakePrepareSceneExport()
        => _prepareSceneExport ??= new PrepareSceneExportUseCase(MakeSceneReader(), TimeZoneInfo.Local, Strings.ExportChannelLabels);

    /// <inheritdoc/>
    public IMainThread MakeMainThread()
        => _mainThread ??= new DalamudMainThread(_framework);

    /// <inheritdoc/>
    public ISceneLogLogger MakeLogger()
        => _logger ??= new DalamudSceneLogLogger(_log);

    /// <inheritdoc/>
    public DalamudGameContext MakeGameContext()
        => _gameContext ??= new DalamudGameContext(
            _clientState,
            _dataManager,
            _playerState,
            new GamePlayerReader(_objectTable, _partyList, _log),
            _log);

    /// <inheritdoc/>
    public IUiOperations MakeUiOperations()
        => _uiOperations ??= new UiOperations(MakeMainThread(), MakeLogger());

    /// <inheritdoc/>
    public WindowNavigator MakeWindowNavigator()
        => _navigator ??= new WindowNavigator();

    /// <inheritdoc/>
    public ChatCommandHandler MakeChatCommandHandler()
        => _chatCommandHandler ??= new ChatCommandHandler(
            MakeStartScene(),
            MakePauseScene(),
            MakeResumeScene(),
            MakeStopScene(),
            MakeUiOperations(),
            MakeGameContext(),
            MakeWindowNavigator(),
            _configuration);

    /// <inheritdoc/>
    public DtrIndicator MakeDtrIndicator()
        => _dtrIndicator ??= new DtrIndicator(_dtrBar, _framework, MakeRecorder(), MakeWindowNavigator(), TimeProvider.System);

    /// <inheritdoc/>
    public FileDialogManager MakeFileDialogManager()
        => _fileDialogManager ??= new FileDialogManager();

    /// <inheritdoc/>
    public ExportSession MakeExportSession()
        => _exportSession ??= new ExportSession(
            MakeExportWriter(),
            MakeExportFiles(),
            MakeSettingsStore(),
            MakeMainThread(),
            MakeLogger());

    /// <inheritdoc/>
    public LibraryStore MakeLibraryStore()
        => _libraryStore ??= new LibraryStore(
            MakeListScenes(),
            MakeListInterruptedScenes(),
            MakeMainThread());

    /// <inheritdoc/>
    public ParticipantsViewModel MakeParticipantsViewModel()
        => _participantsViewModel ??= new ParticipantsViewModel(
            MakeRecorder(),
            MakeUpdateSceneSelection(),
            MakeUiOperations(),
            MakeGameContext());

    /// <inheritdoc/>
    public RecordingViewModel MakeRecordingViewModel()
        => _recordingViewModel ??= new RecordingViewModel(
            MakeStartScene(),
            MakeResumeInterruptedScene(),
            MakeFinishInterruptedScene(),
            MakeRecorder(),
            MakeLibraryStore(),
            MakeParticipantsViewModel(),
            MakeUiOperations(),
            MakeGameContext(),
            MakeSettingsStore(),
            MakeWindowNavigator());

    /// <inheritdoc/>
    public LibraryViewModel MakeLibraryViewModel()
        => _libraryViewModel ??= new LibraryViewModel(
            MakeLibraryStore(),
            MakeRenameScene(),
            MakeDeleteScene(),
            MakeRecorder(),
            MakeUiOperations(),
            MakeWindowNavigator(),
            TimeProvider.System);

    /// <inheritdoc/>
    public SettingsViewModel MakeSettingsViewModel()
        => _settingsViewModel ??= new SettingsViewModel(
            MakeSettingsStore(),
            MakeSetBufferMinutes());

    /// <inheritdoc/>
    public MainViewModel MakeMainViewModel()
        => _mainViewModel ??= new MainViewModel(
            MakePauseScene(),
            MakeResumeScene(),
            MakeStopScene(),
            MakeRecordingViewModel(),
            MakeLibraryStore(),
            MakeUiOperations(),
            MakeWriter(),
            MakeSettingsStore(),
            MakeWindowNavigator(),
            TimeProvider.System,
            _startupWarning);

    private IExportFiles MakeExportFiles()
        => _exportFiles ??= new LocalExportFiles();

    private ISettingsStore MakeSettingsStore()
        => _settingsStore ??= new DalamudSettingsStore(_configuration, _pluginInterface);

    /// <inheritdoc/>
    /// <remarks>NOUVELLE instance à chaque appel : pas de ??= ici.</remarks>
    public ExportViewModel MakeExportViewModel(Guid sceneId, string title)
        => new(sceneId, title, MakePrepareSceneExport(), MakeExportSession(), MakeMainThread(), MakeLogger());

    /// <inheritdoc/>
    /// <remarks>NOUVELLE instance à chaque appel : pas de ??= ici.</remarks>
    public SceneViewModel MakeSceneViewModel(Guid sceneId, string title)
        => new(
            sceneId,
            title,
            MakeSceneReader(),
            MakeUpdateSceneReading(),
            MakeRecorder(),
            MakeWindowNavigator(),
            MakeMainThread(),
            MakeLogger(),
            TimeProvider.System);
}
