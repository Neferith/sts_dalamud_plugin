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
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Players;
using SceneLog.Resources;
using SceneLog.Services;
using SceneLog.Windows;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SceneLog;

/// <summary>
/// Point d'entrée du plugin SceneLog. Enregistre des scènes RP depuis le chat,
/// les nettoie et les exporte. 100 % local. Aucune I/O sur le fil du jeu :
/// le travail disque passe par le SceneWriter, en arrière-plan.
///
/// Rôle : créer le conteneur d'injection et les fenêtres, brancher les
/// événements et tout libérer. Aucun « new » de repository, use case ou service
/// ici — tout vient de <see cref="MainDiContainer"/>.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CmdMain = "/scenelog";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IDtrBar DtrBar { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IPartyList PartyList { get; private set; } = null!;

    private readonly WindowSystem _windowSystem = new("SceneLog");
    private readonly MainDiContainer _container;
    private readonly MainWindow _mainWindow;
    private readonly SceneWindow _sceneWindow;
    private readonly ExportWindow _exportWindow;
    private readonly FileDialogManager _fileDialogManager;

    // Références capturées une fois au démarrage : Dispose ne doit créer aucune instance.
    private readonly SceneRecorder _recorder;
    private readonly SceneWriter _writer;
    private readonly ChatCaptureService _captureService;
    private readonly DalamudGameContext _gameContext;
    private readonly IUiOperations _uiOperations;
    private readonly WindowNavigator _navigator;
    private readonly ChatCommandHandler _commandHandler;
    private readonly DtrIndicator _dtrIndicator;

    private string? _startupWarning;

    /// <summary>Configuration persistée du plugin.</summary>
    public Configuration Configuration { get; }

    /// <summary>Avertissement de démarrage (noms de canaux inconnus de Dalamud), affiché dans la fenêtre.</summary>
    public string? StartupWarning => _startupWarning;

    /// <summary>Dialogue de fichiers : Draw() appelé à chaque image, même fenêtre masquée.</summary>
    internal FileDialogManager FileDialogManager => _fileDialogManager;

    // Accès provisoires pour les fenêtres pas encore passées au view model.
    // Chacun renvoie simplement vers le conteneur ou les services.

    /// <summary>Enregistreur de scènes.</summary>
    public SceneRecorder Recorder => _container.MakeRecorder();

    /// <summary>File d'écriture (métadonnées et flush disque).</summary>
    public ISceneWriteQueue WriteQueue => _container.MakeWriter();

    /// <summary>Dernière erreur de commande, affichée dans la fenêtre.</summary>
    public string? LastCommandError => _uiOperations.LastError;

    /// <summary>Une opération (commande ou action UI) est en cours : les boutons sont désactivés.</summary>
    public bool OperationInProgress => _uiOperations.InProgress;

    /// <summary>Lieu du jeu en cache, mis à jour au chargement, à la connexion et au changement de zone. Lu sur le fil du jeu.</summary>
    public string? GamePlace => _gameContext.CachedPlace;

    /// <summary>Démarre une scène.</summary>
    public IStartSceneUseCase StartScene => _container.MakeStartScene();
    /// <summary>Met la scène en pause.</summary>
    public IPauseSceneUseCase PauseScene => _container.MakePauseScene();
    /// <summary>Reprend une scène en pause.</summary>
    public IResumeSceneUseCase ResumeScene => _container.MakeResumeScene();
    /// <summary>Arrête la scène.</summary>
    public IStopSceneUseCase StopScene => _container.MakeStopScene();
    /// <summary>Liste les scènes interrompues.</summary>
    public IListInterruptedScenesUseCase ListInterruptedScenes => _container.MakeListInterruptedScenes();
    /// <summary>Reprend une scène interrompue.</summary>
    public IResumeInterruptedSceneUseCase ResumeInterruptedScene => _container.MakeResumeInterruptedScene();
    /// <summary>Termine une scène interrompue.</summary>
    public IFinishInterruptedSceneUseCase FinishInterruptedScene => _container.MakeFinishInterruptedScene();
    /// <summary>Renomme une scène de la bibliothèque (titre et lieu).</summary>
    public IRenameSceneUseCase RenameScene => _container.MakeRenameScene();
    /// <summary>Supprime une scène de la bibliothèque.</summary>
    public IDeleteSceneUseCase DeleteScene => _container.MakeDeleteScene();
    /// <summary>Modifie le choix des participants de la scène en cours.</summary>
    public IUpdateSceneSelectionUseCase UpdateSceneSelection => _container.MakeUpdateSceneSelection();
    /// <summary>Modifie les métadonnées de lecture d'une scène.</summary>
    public IUpdateSceneReadingUseCase UpdateSceneReading => _container.MakeUpdateSceneReading();
    /// <summary>Lecture partagée d'une scène : vue lecture et export.</summary>
    public ISceneReader SceneReader => _container.MakeSceneReader();
    /// <summary>Prépare l'export d'une scène.</summary>
    public IPrepareSceneExportUseCase PrepareSceneExport => _container.MakePrepareSceneExport();
    /// <summary>Écrit un export vers un fichier.</summary>
    public ISceneExportWriter ExportWriter => _container.MakeExportWriter();

    /// <summary>Lieu courant, lu sur le fil du jeu. Vide si introuvable, jamais d'exception.</summary>
    public string GetCurrentPlace() => _gameContext.GetCurrentPlace();

    /// <summary>Joueur local, pour les comparaisons de personnes hors de l'enregistreur (interface uniquement). Lu sur le fil du jeu.</summary>
    public Speaker GetLocalPlayerSpeaker() => _gameContext.GetLocalPlayerSpeaker();

    /// <summary>Joueurs autour, lus sur le fil du jeu, AU CLIC SEULEMENT. Copies pures, aucune référence aux objets du jeu conservée.</summary>
    public IReadOnlyList<PlayerCandidate> GetNearbyPlayers() => _gameContext.GetNearbyPlayers();

    /// <summary>Membres de l'équipe, lus sur le fil du jeu, au clic seulement. Copies pures.</summary>
    public IReadOnlyList<PlayerCandidate> GetPartyMembers() => _gameContext.GetPartyMembers();

    /// <summary>Charge la bibliothèque depuis le disque. À appeler hors du fil du jeu.</summary>
    public Task<SceneLibrary> LoadLibraryAsync() => _container.MakeRepository().ListScenesAsync();

    /// <summary>Ouvre la vue lecture sur une scène (lecture seule).</summary>
    public void OpenSceneReader(Guid sceneId, string title) => _navigator.OpenSceneReader(sceneId, title);

    /// <summary>Ouvre la fenêtre d'export sur une scène (état du moment).</summary>
    public void OpenSceneExport(Guid sceneId, string title) => _navigator.OpenSceneExport(sceneId, title);

    /// <summary>Exécute une action déclenchée par l'interface, avec la même gestion d'erreur que les commandes.</summary>
    /// <param name="action">Action à exécuter.</param>
    /// <param name="onSuccess">Rappel optionnel sur le fil du jeu après un succès.</param>
    public void RunUiAction(Func<Task> action, System.Action? onSuccess = null) => _uiOperations.Run(action, onSuccess);

    /// <summary>Initialise le plugin : conteneur, fenêtres, commandes, événements.</summary>
    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        ValidateChannelNames();

        _container = new MainDiContainer(
            PluginInterface, ChatGui, PlayerState, ClientState, DataManager,
            DtrBar, Framework, Log, ObjectTable, PartyList, Configuration);

        // Capturées une fois au démarrage : Dispose ne doit créer aucune instance.
        _recorder = _container.MakeRecorder();
        _writer = _container.MakeWriter();
        _gameContext = _container.MakeGameContext();
        _captureService = _container.MakeCaptureService();
        _uiOperations = _container.MakeUiOperations();
        _navigator = _container.MakeWindowNavigator();
        _commandHandler = _container.MakeChatCommandHandler();
        _dtrIndicator = _container.MakeDtrIndicator();
        _fileDialogManager = _container.MakeFileDialogManager();

        _mainWindow = new MainWindow(this);
        _sceneWindow = new SceneWindow(this);
        _exportWindow = new ExportWindow(this);
        _navigator.Attach(_mainWindow, _sceneWindow, _exportWindow);
        _windowSystem.AddWindow(_mainWindow);
        _windowSystem.AddWindow(_sceneWindow);
        _windowSystem.AddWindow(_exportWindow);

        CommandManager.AddHandler(CmdMain, new CommandInfo(_commandHandler.HandleCommand)
        {
            HelpMessage = Strings.CommandHelp,
        });

        // Une erreur de commande ou d'action UI ouvre la fenêtre avec le motif.
        _uiOperations.Failed += OpenMainWindow;
        // Après les commandes : rechargement de la bibliothèque et rappel de première scène.
        _commandHandler.SceneStarted += NotifySceneStarted;
        _commandHandler.SceneStopped += ReloadLibraryIfOpen;
        // Changement de zone : le cache du lieu est déjà à jour (IGameContext) ;
        // la fenêtre préremplit le lieu si le joueur n'a pas saisi le sien.
        _gameContext.PlaceChanged += OnPlaceChanged;

        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Ordre imposé : arrêter de recevoir les messages, retirer l'interface,
    /// mettre en file la scène active, puis disposer le writer (dernier flush).
    /// Une déconnexion du jeu ne termine pas la scène : rien n'y est abonné.
    /// Aucune instance n'est créée ici : toutes les références ont été capturées
    /// au démarrage.
    /// </remarks>
    public void Dispose()
    {
        // 1. Arrêter de recevoir les messages.
        _captureService.Dispose();

        // 2. Retirer l'interface, les commandes et les abonnements.
        _dtrIndicator.Dispose();
        _gameContext.Dispose();
        _uiOperations.Failed -= OpenMainWindow;
        _commandHandler.SceneStarted -= NotifySceneStarted;
        _commandHandler.SceneStopped -= ReloadLibraryIfOpen;
        _gameContext.PlaceChanged -= OnPlaceChanged;
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        CommandManager.RemoveHandler(CmdMain);
        _windowSystem.RemoveAllWindows();

        // 3. Métadonnées de la scène active en file, avant la fermeture du writer.
        if (_recorder.ActiveSceneId is not null && _recorder.CurrentScene is { } active)
            _writer.EnqueueScene(active);

        // 4. Dernier flush du writer (3 s maximum).
        _writer.Dispose();
    }

    /// <summary>
    /// Vérifie au démarrage que chaque nom connu de <see cref="ChatMessageMapper.MapChannel"/>
    /// existe encore dans <see cref="XivChatType"/> (le mapping se fait par nom). Sinon :
    /// avertissement dans le log et dans la fenêtre.
    /// </summary>
    private void ValidateChannelNames()
    {
        var existing = new HashSet<string>(Enum.GetNames(typeof(XivChatType)));
        var missing = ChatMessageMapper.KnownChannelNames.Where(n => !existing.Contains(n)).ToList();
        if (missing.Count == 0)
            return;

        _startupWarning = $"{Strings.UnknownChannelsWarning} {string.Join(", ", missing)}";
        Log.Warning("[SceneLog] {0}", _startupWarning);
    }

    /// <summary>
    /// Change la durée du tampon : applique <see cref="SceneRecorder.SetBufferMinutes"/>
    /// (bornes et purge immédiate), puis persiste. Exception si hors bornes, sans modifier la configuration.
    /// </summary>
    public void SetBufferMinutes(int minutes)
    {
        _container.MakeRecorder().SetBufferMinutes(minutes);
        Configuration.BufferMinutes = minutes;
        Configuration.Save();
    }

    /// <summary>
    /// Appelé après un démarrage réussi (fenêtre ou commande) : recharge la bibliothèque
    /// et affiche le rappel de première scène s'il n'a jamais été fermé par le joueur.
    /// </summary>
    public void NotifySceneStarted()
    {
        ReloadLibraryIfOpen();
        if (!Configuration.ReminderSeen)
            _mainWindow.ShowReminder();
    }

    /// <summary>Recharge la bibliothèque si la fenêtre est ouverte (commandes start/stop).</summary>
    private void ReloadLibraryIfOpen()
    {
        if (_mainWindow.IsOpen)
            _mainWindow.ReloadLibrary();
    }

    /// <summary>Changement de zone : préremplit le lieu de la fenêtre si le joueur n'a pas saisi le sien.</summary>
    private void OnPlaceChanged() => _mainWindow.OnTerritoryChanged();

    private void DrawUi()
    {
        _windowSystem.Draw();
        // Draw() du dialogue de fichiers À CHAQUE image, même quand la fenêtre
        // d'export est masquée pendant le choix du fichier.
        _fileDialogManager.Draw();
    }

    private void ToggleMainUi() => _navigator.ToggleMainWindow();

    /// <summary>OpenConfigUi / « /scenelog config » : ouvre la fenêtre sur les réglages.</summary>
    private void OpenSettings() => _navigator.OpenSettings();

    /// <summary>Ouverture de la fenêtre principale après une erreur (sans la refermer).</summary>
    private void OpenMainWindow() => _navigator.OpenMainWindow();
}
