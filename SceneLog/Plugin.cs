using Dalamud.Game.Command;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using SceneLog.Chat;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;
using SceneLog.Domain.UseCases;
using SceneLog.Players;
using SceneLog.Repository;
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
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CmdMain = "/scenelog";
    private const string DtrTitle = "SceneLog";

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
    private readonly MainWindow _mainWindow;
    private readonly SceneWindow _sceneWindow;
    private readonly ExportWindow _exportWindow;
    private readonly FileDialogManager _fileDialogManager = new();
    private readonly ChatCaptureService _captureService;
    private readonly GamePlayerReader _playerReader;
    private readonly SceneRecorder _recorder;
    private readonly FileSceneRepository _repository;
    private readonly SceneWriter _writer;
    private readonly IDtrBarEntry _dtrEntry;

    private string? _lastCommandError;
    private string? _startupWarning;
    private string? _cachedGamePlace;
    private int _pendingOperations;
    private string _lastDtrText = string.Empty;
    private RecorderState _lastDtrState = RecorderState.Idle;
    private int _lastDtrUpdateMs;

    /// <summary>Configuration persistée du plugin.</summary>
    public Configuration Configuration { get; }

    /// <summary>Enregistreur de scènes.</summary>
    public SceneRecorder Recorder => _recorder;

    /// <summary>File d'écriture (métadonnées et flush disque).</summary>
    public ISceneWriteQueue WriteQueue => _writer;

    /// <summary>Dernière erreur de commande, affichée dans la fenêtre.</summary>
    public string? LastCommandError => _lastCommandError;

    /// <summary>Avertissement de démarrage (noms de canaux inconnus de Dans), affiché dans la fenêtre.</summary>
    public string? StartupWarning => _startupWarning;

    /// <summary>Lieu du jeu en cache (lot 5.4), mis à jour au chargement, à la connexion et au changement de zone. Lu sur le fil du jeu.</summary>
    public string? GamePlace => _cachedGamePlace;

    /// <summary>Démarre une scène.</summary>
    public IStartSceneUseCase StartScene { get; }
    /// <summary>Met la scène en pause.</summary>
    public IPauseSceneUseCase PauseScene { get; }
    /// <summary>Reprend une scène en pause.</summary>
    public IResumeSceneUseCase ResumeScene { get; }
    /// <summary>Arrête la scène.</summary>
    public IStopSceneUseCase StopScene { get; }
    /// <summary>Liste les scènes interrompues.</summary>
    public IListInterruptedScenesUseCase ListInterruptedScenes { get; }
    /// <summary>Reprend une scène interrompue.</summary>
    public IResumeInterruptedSceneUseCase ResumeInterruptedScene { get; }
    /// <summary>Termine une scène interrompue.</summary>
    public IFinishInterruptedSceneUseCase FinishInterruptedScene { get; }
    /// <summary>Renomme une scène de la bibliothèque (titre et lieu).</summary>
    public IRenameSceneUseCase RenameScene { get; }
    /// <summary>Supprime une scène de la bibliothèque.</summary>
    public IDeleteSceneUseCase DeleteScene { get; }
    /// <summary>Modifie le choix des participants de la scène en cours.</summary>
    public IUpdateSceneSelectionUseCase UpdateSceneSelection { get; }
    /// <summary>Modifie les métadonnées de lecture d'une scène (lot 6.2).</summary>
    public IUpdateSceneReadingUseCase UpdateSceneReading { get; }
    /// <summary>Lecture partagée d'une scène : vue lecture et export (lot 7.2).</summary>
    public ISceneReader SceneReader { get; }
    /// <summary>Prépare l'export d'une scène (lot 7.2).</summary>
    public IPrepareSceneExportUseCase PrepareSceneExport { get; }
    /// <summary>Écrit un export vers un fichier (lot 7.2).</summary>
    public ISceneExportWriter ExportWriter { get; }
    /// <summary>Dialogue de fichiers (lot 7.2) : Draw() appelé à chaque image, même fenêtre masquée.</summary>
    internal FileDialogManager FileDialogManager => _fileDialogManager;

    /// <summary>Initialise le plugin : stockage, enregistreur, writer, use cases, UI, DTR.</summary>
    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        ValidateChannelNames();

        _repository = new FileSceneRepository(PluginInterface.ConfigDirectory.FullName);
        _recorder = new SceneRecorder(TimeProvider.System, Configuration.GetClampedBufferMinutes());
        _writer = new SceneWriter(_repository, _recorder);

        StartScene = new StartSceneUseCase(_recorder, _writer, TimeProvider.System, TimeZoneInfo.Local);
        PauseScene = new PauseSceneUseCase(_recorder, _writer);
        ResumeScene = new ResumeSceneUseCase(_recorder, _writer);
        StopScene = new StopSceneUseCase(_recorder, _writer);
        ListInterruptedScenes = new ListInterruptedScenesUseCase(_repository, _recorder);
        ResumeInterruptedScene = new ResumeInterruptedSceneUseCase(_recorder, _writer, _repository);
        FinishInterruptedScene = new FinishInterruptedSceneUseCase(_repository, _writer, _recorder);
        RenameScene = new RenameSceneUseCase(_repository, _writer, _recorder);
        DeleteScene = new DeleteSceneUseCase(_writer, _recorder);
        UpdateSceneSelection = new UpdateSceneSelectionUseCase(_recorder, _writer);
        UpdateSceneReading = new UpdateSceneReadingUseCase(_repository, _writer, _recorder);
        SceneReader = new SceneSnapshotReader(_repository, _writer, _recorder);
        PrepareSceneExport = new PrepareSceneExportUseCase(SceneReader, TimeZoneInfo.Local, Strings.ExportChannelLabels);
        ExportWriter = new SceneExportWriter();

        _captureService = new ChatCaptureService(ChatGui, PlayerState, _recorder, () => Configuration.GetEnabledChannels(), () => _cachedGamePlace, Log);
        _playerReader = new GamePlayerReader(ObjectTable, PartyList, Log);
        _mainWindow = new MainWindow(this);
        _sceneWindow = new SceneWindow(this);
        _exportWindow = new ExportWindow(this);
        _windowSystem.AddWindow(_mainWindow);
        _windowSystem.AddWindow(_sceneWindow);
        _windowSystem.AddWindow(_exportWindow);

        _dtrEntry = DtrBar.Get(DtrTitle, new SeStringBuilder().AddText(string.Empty).Build());
        _dtrEntry.OnClick = _ => ToggleMainUi();
        _dtrEntry.Shown = false;

        CommandManager.AddHandler(CmdMain, new CommandInfo(OnCommand)
        {
            HelpMessage = Strings.CommandHelp,
        });

        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        Framework.Update += OnFrameworkUpdate;
        ClientState.TerritoryChanged += OnTerritoryChanged;
        ClientState.Login += OnLogin;

        // Lieu du jeu en cache au chargement (lot 5.4).
        RefreshGamePlaceCache();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Ordre imposé : arrêter de recevoir les messages, retirer l'interface,
    /// mettre en file la scène active, puis disposer le writer (dernier flush).
    /// Une déconnexion du jeu ne termine pas la scène : rien n'y est abonné.
    /// </remarks>
    public void Dispose()
    {
        // 1. Arrêter de recevoir les messages.
        _captureService.Dispose();

        // 2. Retirer l'interface.
        Framework.Update -= OnFrameworkUpdate;
        ClientState.TerritoryChanged -= OnTerritoryChanged;
        ClientState.Login -= OnLogin;
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        CommandManager.RemoveHandler(CmdMain);
        _dtrEntry.Remove();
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
    /// Lieu courant, lu sur le fil du jeu. Vide si introuvable, jamais d'exception.
    /// </summary>
    public string GetCurrentPlace()
    {
        try
        {
            var territoryId = ClientState.TerritoryType;
            if (territoryId == 0)
                return string.Empty;

            var sheet = DataManager.GetExcelSheet<TerritoryType>();
            if (sheet is null)
                return string.Empty;

            var row = sheet.GetRowOrDefault(territoryId);
            if (row is null)
                return string.Empty;

            return row.Value.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[SceneLog] Lieu introuvable.");
            return string.Empty;
        }
    }

    /// <summary>
    /// Change la durée du tampon : applique <see cref="SceneRecorder.SetBufferMinutes"/>
    /// (bornes et purge immédiate), puis persiste. Exception si hors bornes, sans modifier la configuration.
    /// </summary>
    public void SetBufferMinutes(int minutes)
    {
        _recorder.SetBufferMinutes(minutes);
        Configuration.BufferMinutes = minutes;
        Configuration.Save();
    }

    /// <summary>
    /// Joueur local, pour les comparaisons de personnes hors de l'enregistreur
    /// (interface uniquement). Lu sur le fil du jeu.
    /// </summary>
    public Speaker GetLocalPlayerSpeaker() => new(
        PlayerState.CharacterName ?? string.Empty,
        PlayerState.HomeWorld.ValueNullable?.Name.ExtractText());

    /// <summary>
    /// Joueurs autour, lus sur le fil du jeu, AU CLIC SEULEMENT (ouverture de la liste,
    /// bouton Actualiser). Copies pures, aucune référence aux objets du jeu conservée.
    /// </summary>
    public IReadOnlyList<PlayerCandidate> GetNearbyPlayers() => _playerReader.ReadNearbyPlayers();

    /// <summary>
    /// Membres de l'équipe, lus sur le fil du jeu, au clic seulement. Copies pures.
    /// </summary>
    public IReadOnlyList<PlayerCandidate> GetPartyMembers() => _playerReader.ReadPartyMembers();

    private void OnCommand(string command, string args)
    {
        var trimmed = args.Trim();
        var spaceIndex = trimmed.IndexOf(' ');
        var verb = (spaceIndex < 0 ? trimmed : trimmed[..spaceIndex]).ToLowerInvariant();
        var rest = spaceIndex < 0 ? string.Empty : trimmed[(spaceIndex + 1)..].Trim();

        switch (verb)
        {
            case "start":
                // La commande reste en « Tout le monde » : le mode Selected se règle
                // dans la fenêtre, avant de cliquer sur Démarrer.
                RunCommand(() => StartScene.ExecuteAsync(rest, GetCurrentPlace(), includeRecentBuffer: false, Configuration.Cleaning,
                    ParticipantMode.Everyone, [], _cachedGamePlace), NotifySceneStarted);
                break;
            case "pause":
                RunCommand(() => PauseScene.ExecuteAsync());
                break;
            case "resume":
                RunCommand(() => ResumeScene.ExecuteAsync());
                break;
            case "stop":
                RunCommand(() => StopScene.ExecuteAsync(), ReloadLibraryIfOpen);
                break;
            case "config":
                OpenSettings();
                break;
            default:
                ToggleMainUi();
                break;
        }
    }

    /// <summary>Une opération (commande ou action UI) est en cours : les boutons sont désactivés.</summary>
    public bool OperationInProgress => _pendingOperations > 0;

    /// <summary>Charge la bibliothèque depuis le disque. À appeler hors du fil du jeu.</summary>
    public Task<SceneLibrary> LoadLibraryAsync() => _repository.ListScenesAsync();

    /// <summary>Ouvre la vue lecture sur une scène (lot 6.1, lecture seule).</summary>
    public void OpenSceneReader(Guid sceneId, string title) => _sceneWindow.OpenScene(sceneId, title);

    /// <summary>Ouvre la fenêtre d'export sur une scène (lot 7.2, état du moment).</summary>
    public void OpenSceneExport(Guid sceneId, string title) => _exportWindow.OpenScene(sceneId, title);

    /// <summary>Charge les métadonnées d'une scène. À appeler hors du fil du jeu.</summary>
    public Task<Scene?> LoadSceneAsync(Guid sceneId) => _repository.LoadSceneAsync(sceneId);

    /// <summary>Lecture incrémentale du journal d'une scène. À appeler hors du fil du jeu.</summary>
    public Task<SceneEntriesPage> LoadEntriesPageAsync(Guid sceneId, long offset) => _repository.LoadEntriesPageAsync(sceneId, offset);

    /// <summary>Exécute une action déclenchée par l'interface, avec la même gestion d'erreur que les commandes.</summary>
    /// <param name="action">Action à exécuter.</param>
    /// <param name="onSuccess">Rappel optionnel sur le fil du jeu après un succès.</param>
    public void RunUiAction(Func<Task> action, System.Action? onSuccess = null) => RunCommand(action, onSuccess);

    /// <summary>
    /// Exécute une commande : le changement d'état est synchrone sur le fil du jeu,
    /// le flush disque continue en arrière-plan. Toute erreur ouvre la fenêtre avec
    /// le motif — jamais de message dans le chat.
    /// </summary>
    private void RunCommand(Func<Task> action, System.Action? onSuccess = null)
    {
        _lastCommandError = null;
        try
        {
            var task = action();
            _pendingOperations++;
            _ = task.ContinueWith(t => Framework.RunOnTick(() =>
            {
                _pendingOperations--;
                if (t.IsFaulted)
                    ShowError(t.Exception!.GetBaseException());
                else if (!t.IsCanceled)
                    onSuccess?.Invoke();
            }));
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ShowError(Exception ex)
    {
        _lastCommandError = ex.Message;
        // L'identifiant de la scène reste dans le log, jamais affiché au joueur.
        if (ex is SceneRefusedException refused)
            Log.Warning("[SceneLog] {0} (scène {1})", ex.Message, refused.SceneId);
        else
            Log.Warning("[SceneLog] {0}", ex.Message);
        _mainWindow.IsOpen = true;
    }

    /// <summary>Recharge la bibliothèque si la fenêtre est ouverte (commandes start/stop).</summary>
    private void ReloadLibraryIfOpen()
    {
        if (_mainWindow.IsOpen)
            _mainWindow.ReloadLibrary();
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

    /// <summary>Changement de zone : met à jour le lieu en cache (lot 5.4, n'écrit rien)
    /// et préremplit le lieu de la fenêtre si le joueur n'a pas saisi le sien.</summary>
    private void OnTerritoryChanged(uint territoryId)
    {
        RefreshGamePlaceCache();
        _mainWindow.OnTerritoryChanged();
    }

    /// <summary>Connexion : remet à jour le lieu en cache (lot 5.4).</summary>
    private void OnLogin() => RefreshGamePlaceCache();

    /// <summary>
    /// Met à jour le lieu du jeu en cache (lot 5.4). Lu sur le fil du jeu, au chargement,
    /// à la connexion et au changement de zone — jamais à chaque message. Vide si
    /// introuvable, jamais d'exception (GetCurrentPlace garanti).
    /// </summary>
    private void RefreshGamePlaceCache()
    {
        var place = GetCurrentPlace();
        _cachedGamePlace = string.IsNullOrEmpty(place) ? null : place;
    }

    /// <summary>
    /// Met à jour l'indicateur DTR. Texte modifié uniquement s'il change ; durée =
    /// temps écoulé depuis StartedAt. Recalcul limité à 2 Hz hors changement d'état.
    /// </summary>
    private void OnFrameworkUpdate(IFramework framework)
    {
        var state = _recorder.State;
        var nowMs = Environment.TickCount;
        var stateChanged = state != _lastDtrState;

        if (!stateChanged && nowMs - _lastDtrUpdateMs < 500)
            return;

        _lastDtrState = state;
        _lastDtrUpdateMs = nowMs;

        var shown = state != RecorderState.Idle;
        var text = string.Empty;
        if (state != RecorderState.Idle)
        {
            var scene = _recorder.CurrentScene;
            var elapsed = scene is null ? TimeSpan.Zero : SceneLogFormat.Elapsed(scene, TimeProvider.System);
            text = SceneLogFormat.FormatDtrText(state, elapsed);
        }

        if (text != _lastDtrText)
        {
            _lastDtrText = text;
            _dtrEntry.Text = new SeStringBuilder().AddText(text).Build();
        }

        if (_dtrEntry.Shown != shown)
            _dtrEntry.Shown = shown;
    }

    private void DrawUi()
    {
        _windowSystem.Draw();
        // Draw() du dialogue de fichiers À CHAQUE image, même quand la fenêtre
        // d'export est masquée pendant le choix (lot 7.2).
        _fileDialogManager.Draw();
    }

    private void ToggleMainUi() => _mainWindow.Toggle();

    /// <summary>OpenConfigUi / « /scenelog config » : ouvre la fenêtre sur les réglages.</summary>
    private void OpenSettings() => _mainWindow.OpenSettings();
}
