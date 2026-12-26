using Dalamud.Game.Chat;
using Dalamud.Game.Command;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using Sts.Domain;
using Sts.Domain.DataSource;
using Sts.Domain.Dice;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using STSPlugin.Auth;
using STSPlugin.CharacterUseCases;
using STSPlugin.ConfigDomain;
using STSPlugin.Presentation;
using STSPlugin.Repository;
using STSPlugin.Services;
using STSPlugin.UseCases.Auth;
using STSPlugin.Windows;
using STSPlugin.Windows.Sheet;
using STSPlugin.Windows.Ui;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace STSPlugin;

public sealed class Plugin : IDalamudPlugin
{
    private const string CmdMain = "/sts";

    [PluginService] public static IFramework Framework { get; private set; }

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;

    public Configuration Configuration { get; init; }
    public StsEngine Engine { get; init; }

    public CharacterStore CharacterStore { get; init; }

    /// <summary>Modification des fiches sur copie.</summary>
    public CharacterEditor CharacterEditor { get; }

    /// <summary>Rechargement, création et suppression des fiches.</summary>
    public CharacterRoster CharacterRoster { get; }

    /// <summary>Indique qu'une fiche est en cours d'écriture ou que la liste se recharge.</summary>
    public bool IsCharacterOperationRunning
        => CharacterRoster.IsBusy || CharacterEditor.IsBusy || QuickbarDraft.HasPending;

    /// <summary>Actions cochées en attente d'enregistrement.</summary>
    public QuickbarSelectionDraft QuickbarDraft { get; }

    /// <summary>Connexion au site.</summary>
    public BackgroundOperation SignInOperation { get; } = new(action => Framework.RunOnTick(action));

    /// <summary>Rechargement des règles.</summary>
    public BackgroundOperation RulesOperation { get; } = new(action => Framework.RunOnTick(action));

    /// <summary>Provenance des règles du site, ou null si elles viennent seulement de ce PC.</summary>
    public DataOrigin? RulesOrigin => _factory.RulesOrigin;

    /// <summary>Indique que les fiches viennent du site, et non de ce PC.</summary>
    public bool UsesSiteCharacters => _factory.UsesSiteCharacters;

    private readonly MainDiContainer _factory;
    public ICharacterRepository CharacterRepository { get; init; }
    public TraitRepository TraitRepository { get; private set; }
    public JobRepository JobRepository { get; private set; }
    public ActionRepository ActionRepository { get; private set; }
    public AbilityRepository AbilityRepository { get; private set; }

    // --- use cases auth ---
    public AuthState AuthState { get; init; }
    public ILoginUseCase Login { get; init; }
    public ILogoutUseCase Logout { get; init; }
    public IGetTokenUseCase GetToken { get; init; }

    // --- use cases personnages ---
    public IGetAllCharactersUseCase GetAllCharacters { get; private set; }
    public GetActiveCharacterUseCase GetActiveCharacter { get; private set; }
    public ICreateCharacterUseCase CreateCharacter { get; private set; }
    public IUpdateCharacterUseCase UpdateCharacter { get; private set; }
    public IDeleteCharacterUseCase DeleteCharacter { get; private set; }
    public SetActiveCharacterUseCase SetActiveCharacter { get; private set; }

    /// <summary>Use case d'upload de portrait (local ou remote selon le mode).</summary>
    public IUploadCharacterImageUseCase UploadCharacterImage { get; private set; }

    // --- use cases traits / job ---
    public SetJobUseCase SetJob { get; private set; }
    public SetOriginTraitUseCase SetOriginTrait { get; private set; }
    public EquipTraitUseCase EquipTrait { get; private set; }
    public UnequipTraitUseCase UnequipTrait { get; private set; }

    // --- use cases actions ---
    public GetActionsForCharacterUseCase GetActionsForCharacter { get; private set; }
    public CreateCustomActionUseCase CreateCustomAction { get; private set; }
    public DeleteCustomActionUseCase DeleteCustomAction { get; private set; }

    // --- use cases compétences ---
    public EquipAbilityUseCase EquipAbility { get; private set; }
    public UnequipAbilityUseCase UnequipAbility { get; private set; }
    public SetSkillPointsUseCase SetSkillPoints { get; private set; }

    // --- use cases certifications ---
    public AddCertificationUseCase AddCertification { get; private set; }
    public RemoveCertificationUseCase RemoveCertification { get; private set; }

    // --- use cases inventaire ---
    public AddInventoryItemUseCase AddInventoryItem { get; private set; }
    public RemoveInventoryItemUseCase RemoveInventoryItem { get; private set; }
    public SetItemSlotUseCase SetItemSlot { get; private set; }
    public ReorderInventoryUseCase ReorderInventory { get; private set; }
    public SetItemIconUseCase SetItemIcon { get; private set; }

    private readonly WindowSystem windowSystem = new("STSPlugin");
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    private readonly ActionsWindow actionsWindow;
    private QuickbarWindow? quickbarWindow;

    private readonly Dictionary<Guid, CharacterWindow> _characterWindows = new();
    private readonly Dictionary<Guid, SheetWindow> _sheetWindows = new();

    /// <summary>Service de chargement et cache des portraits de personnages.</summary>
    public CharacterImageService CharacterImages { get; private set; }

    /// <summary>Composants graphiques partagés par les fenêtres.</summary>
    public Widgets Widgets { get; }

    private readonly RollTimeout _rollTimeout = new(TimeProvider.System);
    private readonly SessionResetGuard _sessionResetGuard = new();
    private readonly CharacterImageUrlTracker _imageUrlTracker = new();

    /// <summary>Indique que le /random attendu est resté sans réponse.</summary>
    public bool HasNoResponse => _rollTimeout.HasNoResponse;

    /// <summary>Indique qu'un jet initial expiré interdit le reroll.</summary>
    public bool IsRerollBlocked => _rollTimeout.IsRerollBlocked;

    /// <summary>Nom de l'action du dernier jet demandé, ou null pour un jet libre.</summary>
    public string? RequestedActionName { get; private set; }

    /// <summary>État du jet, lu par la zone de résultat et la barre de raccourcis.</summary>
    internal DiceCardInput DiceCardInput => new(
        Engine.State,
        Engine.LastResult,
        RequestedActionName,
        HasNoResponse,
        IsRerollBlocked,
        Engine.EffectivePalier,
        Engine.RerollsLeft,
        Engine.RerollsTotal);

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        CharacterStore = new CharacterStore();
        CharacterEditor = new CharacterEditor(CharacterStore, action => Framework.RunOnTick(action));
        QuickbarDraft = new QuickbarSelectionDraft(CharacterEditor, () => UpdateCharacter!);
        CharacterRoster = new CharacterRoster(
            CharacterStore,
            action => Framework.RunOnTick(action),
            () => GetAllCharacters!,
            () => CreateCharacter!,
            () => DeleteCharacter!,
            () => SetActiveCharacter!);

        // --- Container ---
        IPluginFactory factory = new MainDiContainer(CharacterStore, Configuration, PluginInterface, Log);
        _factory = (MainDiContainer)factory;

        // --- Services ---
        CharacterImages = new CharacterImageService(TextureProvider, _factory.MakeCharacterImageStorage(), Log);

        // --- Engine ---
        Engine = factory.MakeEngine();

        // --- Repositories ---
        CharacterRepository = factory.MakeCharacterRepository();
        TraitRepository = factory.MakeTraitRepository();
        JobRepository = factory.MakeJobRepository();
        ActionRepository = factory.MakeActionRepository();
        AbilityRepository = factory.MakeAbilityRepository();

        // --- Use cases auth ---
        AuthState = _factory.MakeAuthState();
        Login = _factory.MakeLogin();
        Logout = _factory.MakeLogout();
        GetToken = _factory.MakeGetToken();

        // --- Use cases personnages ---
        GetAllCharacters = factory.MakeGetAllCharacters();
        GetActiveCharacter = factory.MakeGetActiveCharacter();
        CreateCharacter = factory.MakeCreateCharacter();
        UpdateCharacter = factory.MakeUpdateCharacter();
        DeleteCharacter = factory.MakeDeleteCharacter();
        SetActiveCharacter = factory.MakeSetActiveCharacter();
        UploadCharacterImage = factory.MakeUploadCharacterImage();

        // --- Use cases traits / job ---
        SetJob = factory.MakeSetJob();
        SetOriginTrait = factory.MakeSetOriginTrait();
        EquipTrait = factory.MakeEquipTrait();
        UnequipTrait = factory.MakeUnequipTrait();

        // --- Use cases actions ---
        GetActionsForCharacter = factory.MakeGetActionsForCharacter();
        CreateCustomAction = factory.MakeCreateCustomAction();
        DeleteCustomAction = factory.MakeDeleteCustomAction();

        // --- Use cases compétences ---
        EquipAbility = factory.MakeEquipAbility();
        UnequipAbility = factory.MakeUnequipAbility();
        SetSkillPoints = factory.MakeSetSkillPoints();

        // --- Use cases certifications ---
        AddCertification = factory.MakeAddCertification();
        RemoveCertification = factory.MakeRemoveCertification();

        // --- Use cases inventaire ---
        AddInventoryItem = factory.MakeAddInventoryItem();
        RemoveInventoryItem = factory.MakeRemoveInventoryItem();
        SetItemSlot = factory.MakeSetItemSlot();
        ReorderInventory = factory.MakeReorderInventory();
        SetItemIcon = factory.MakeSetItemIcon();

        // --- Rang par défaut depuis la config en attendant le fetch initial ---
        if (Enum.TryParse<RankKey>(Configuration.LastRank, out var rankKey))
            Engine.ChangeRank(rankKey);

        // --- Abonnements store ---
        // Les fetchs arrivent sur un fil d'arrière-plan : retour au fil du jeu.
        _factory.CharacterStore.OnActiveChanged += () =>
        {
            Framework.RunOnTick(() => RefreshEquippedTraits(_factory.CharacterStore.Active));
        };

        _factory.CharacterStore.OnListChanged += () =>
        {
            Framework.RunOnTick(() =>
            {
                var currentUrls = _factory.CharacterStore.All.ToDictionary(c => c.Id, c => c.ImageUrl);
                foreach (var id in _imageUrlTracker.Update(currentUrls))
                    CharacterImages.Invalidate(id);

                // Enregistrer une fiche supprimée la recréerait sur le site.
                foreach (var id in _characterWindows.Keys.Where(id => !currentUrls.ContainsKey(id)).ToList())
                    CloseCharacterWindow(id);
                foreach (var id in _sheetWindows.Keys.Where(id => !currentUrls.ContainsKey(id)).ToList())
                    CloseSheet(id);
            });
        };

        // --- Auth : abonnement changement d'état + login automatique ---
        // La connexion se termine en arrière-plan : retour au fil du jeu.
        AuthState.OnAuthChanged += () => Framework.RunOnTick(ReloadCharacters);

        // --- Auto-login ---
        if (Configuration.DataSourceMode == DataSourceMode.Remote)
            SignInWithSavedAccount();

        // --- Windows ---
        Widgets = new Widgets(PluginInterface.UiBuilder);
        mainWindow = new MainWindow(this);
        configWindow = new ConfigWindow(this);
        actionsWindow = new ActionsWindow(this);

        windowSystem.AddWindow(mainWindow);
        windowSystem.AddWindow(configWindow);
        windowSystem.AddWindow(actionsWindow);

        // --- Fetch initial — peuple le store → OnActiveChanged → RefreshEquippedTraits ---
        _ = Task.Run(() => GetAllCharacters.ExecuteAsync());

        CommandManager.AddHandler(CmdMain, new CommandInfo(OnCommand)
        {
            HelpMessage = "Ouvre/ferme l'interface STS. \"/sts roll\" lance les dés. \"/sts roll <id>\" lance une action. \"/sts quickbar\" ouvre la barre."
        });

        ChatGui.ChatMessage += OnChatMessage;

        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
    }

    public void Dispose()
    {
        try
        {
            ChatGui.ChatMessage -= OnChatMessage;
            PluginInterface.UiBuilder.Draw -= DrawUi;
            PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
            PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;

            foreach (var w in _characterWindows.Values)
                windowSystem.RemoveWindow(w);
            _characterWindows.Clear();
            _sheetWindows.Clear();

            // Libérer toutes les textures de portraits (cachées + en file)
            CharacterImages.Dispose();

            CommandManager.RemoveHandler(CmdMain);
            windowSystem.RemoveAllWindows();
        }
        finally
        {
            Widgets.Dispose();
        }
    }

    // ------------------------------------------------------------------ Réglages

    /// <summary>Recharge les règles en arrière-plan, puis les met en service.</summary>
    public void ReloadRules()
    {
        RulesOperation.TryRun(() =>
        {
            var dataSource = _factory.CreateDataSource();
            dataSource.Load();

            return Task.FromResult<Action>(() =>
            {
                _factory.UseDataSource(dataSource);
                TraitRepository = _factory.MakeTraitRepository();
                JobRepository = _factory.MakeJobRepository();
                ActionRepository = _factory.MakeActionRepository();
                AbilityRepository = _factory.MakeAbilityRepository();
                AssignCharacterUseCases();
                RefreshEquippedTraits();

                Log.Information("[STS] Règles rechargées — mode : {0}, url : {1}",
                    Configuration.DataSourceMode, Configuration.ApiBaseUrl);
            });
        });
    }

    /// <summary>Change la source des fiches et des règles, puis recharge les deux.</summary>
    /// <param name="mode">Source choisie.</param>
    public void ChangeDataSourceMode(DataSourceMode mode)
    {
        if (Configuration.DataSourceMode == mode) return;

        Configuration.DataSourceMode = mode;
        Configuration.Save();
        ReloadRules();

        // Une connexion lancée ici recharge elle-même les fiches quand elle se termine.
        var isSigningIn = mode == DataSourceMode.Remote
            && !AuthState.IsAuthenticated
            && SignInWithSavedAccount();
        if (!isSigningIn)
            ReloadCharacters();
    }

    /// <summary>Change l'adresse du site. Le compte est déconnecté : son mot de passe ne part pas vers une autre adresse sans clic.</summary>
    /// <param name="address">Nouvelle adresse.</param>
    public void ChangeSiteAddress(string address)
    {
        if (Configuration.ApiBaseUrl == address) return;

        Configuration.ApiBaseUrl = address;
        Configuration.Save();
        Logout.Execute();
        ReloadRules();
    }

    /// <summary>Enregistre le compte du site.</summary>
    /// <param name="username">Nom d'utilisateur.</param>
    /// <param name="password">Mot de passe.</param>
    public void SaveAccount(string username, string password)
    {
        Configuration.PlayerUsername = username;
        Configuration.PlayerPassword = password;
        Configuration.Save();
    }

    /// <summary>Se connecte au site avec le compte enregistré. L'échec est donné par <see cref="AuthState"/>.</summary>
    /// <returns>Vrai si une connexion est lancée.</returns>
    public bool SignInWithSavedAccount()
    {
        var username = Configuration.PlayerUsername;
        var password = Configuration.PlayerPassword;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return false;

        var login = Login;
        return SignInOperation.TryRun(async () =>
        {
            await login.ExecuteAsync(username, password);
            return () => { };
        });
    }

    /// <summary>Reprend les fiches de la source en cours, après une connexion ou un changement de source.</summary>
    private void ReloadCharacters()
    {
        _factory.ReloadCharacterRepository();
        AssignCharacterUseCases();
        CharacterImages.SetStorage(_factory.MakeCharacterImageStorage());

        // Connexion ratée : les fiches de ce PC remplacent celles du site, sans rien dire du personnage actif.
        var isFallback = Configuration.DataSourceMode == DataSourceMode.Remote && AuthState.LastError is not null;
        var activeId = Configuration.ActiveCharacterId;
        var getAll = GetAllCharacters;
        _ = Task.Run(async () =>
        {
            try
            {
                // Le use case remplit aussi le store, qui prévient les fenêtres.
                var all = await getAll.ExecuteAsync();
                var loadedIds = all.Select(c => c.Id).ToList();
                _ = Framework.RunOnTick(() =>
                {
                    if (Configuration.ActiveCharacterId == activeId
                        && ActiveCharacterRules.ShouldForget(activeId, loadedIds, isFallback))
                        SetActiveCharacter.Execute(null);
                });
            }
            catch (Exception ex)
            {
                Log.Warning("[STS] Rechargement des fiches échoué : {0}", ex.Message);
            }
        });
    }

    /// <summary>Relit tous les use cases des fiches, reconstruits quand la source ou les règles changent.</summary>
    private void AssignCharacterUseCases()
    {
        GetAllCharacters = _factory.MakeGetAllCharacters();
        GetActiveCharacter = _factory.MakeGetActiveCharacter();
        CreateCharacter = _factory.MakeCreateCharacter();
        UpdateCharacter = _factory.MakeUpdateCharacter();
        DeleteCharacter = _factory.MakeDeleteCharacter();
        SetActiveCharacter = _factory.MakeSetActiveCharacter();
        UploadCharacterImage = _factory.MakeUploadCharacterImage();
        SetJob = _factory.MakeSetJob();
        SetOriginTrait = _factory.MakeSetOriginTrait();
        EquipTrait = _factory.MakeEquipTrait();
        UnequipTrait = _factory.MakeUnequipTrait();
        GetActionsForCharacter = _factory.MakeGetActionsForCharacter();
        CreateCustomAction = _factory.MakeCreateCustomAction();
        DeleteCustomAction = _factory.MakeDeleteCustomAction();
        EquipAbility = _factory.MakeEquipAbility();
        UnequipAbility = _factory.MakeUnequipAbility();
        SetSkillPoints = _factory.MakeSetSkillPoints();
        AddCertification = _factory.MakeAddCertification();
        RemoveCertification = _factory.MakeRemoveCertification();
        AddInventoryItem = _factory.MakeAddInventoryItem();
        RemoveInventoryItem = _factory.MakeRemoveInventoryItem();
        SetItemSlot = _factory.MakeSetItemSlot();
        ReorderInventory = _factory.MakeReorderInventory();
        SetItemIcon = _factory.MakeSetItemIcon();
    }

    private void OnCommand(string command, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "roll":
            case "r":
                mainWindow.IsOpen = true;
                StartRoll(action: null);
                break;
            case string s when s.StartsWith("roll ") || s.StartsWith("r "):
                {
                    var actionId = args.Trim().Split(' ', 2)[1].Trim();
                    var active = GetActiveCharacter.Execute();
                    var action = active != null
                        ? GetActionsForCharacter.GetAll(active).FirstOrDefault(a => a.Id == actionId)
                        : null;

                    if (action is null) PrintInfo($"Action inconnue : {actionId}");
                    else
                    {
                        mainWindow.IsOpen = true;
                        StartRoll(action);
                    }
                    break;
                }
            case "reroll":
            case "rr":
                StartReroll();
                break;
            case "quickbar":
            case "qb":
                ToggleQuickbar();
                break;
            case "sheet":
                // Temporaire : la nouvelle fiche se teste à côté de l'ancienne.
                if (CharacterStore.Active is { } sheetCharacter)
                    OpenSheet(sheetCharacter.Id);
                else
                    PrintInfo("Aucun personnage actif.");
                break;
            case "config":
                configWindow.Toggle();
                break;
            default:
                ToggleMainUi();
                break;
        }
    }

    public void OpenCharacterWindow(Character character)
    {
        if (_characterWindows.TryGetValue(character.Id, out var existing))
        {
            existing.IsOpen = true;
            return;
        }

        var window = new CharacterWindow(this, character);
        _characterWindows[character.Id] = window;
        windowSystem.AddWindow(window);
        window.IsOpen = true;
    }

    /// <summary>Ouvre la nouvelle fiche d'un personnage, ou la ramène avec son brouillon.</summary>
    /// <param name="characterId">Identifiant du personnage.</param>
    public void OpenSheet(Guid characterId)
    {
        if (!_sheetWindows.TryGetValue(characterId, out var window))
        {
            window = new SheetWindow(this, characterId);
            _sheetWindows[characterId] = window;
            windowSystem.AddWindow(window);
        }

        window.IsOpen = true;
        window.BringToFront();
    }

    private void CloseSheet(Guid id)
    {
        if (!_sheetWindows.Remove(id, out var window))
            return;

        window.IsOpen = false;
        windowSystem.RemoveWindow(window);
    }

    private void CloseCharacterWindow(Guid id)
    {
        if (!_characterWindows.Remove(id, out var window))
            return;

        window.IsOpen = false;
        windowSystem.RemoveWindow(window);
    }

    public void RefreshCharacterWindows(IReadOnlyList<Character> freshCharacters)
    {
        foreach (var (id, window) in _characterWindows)
        {
            var fresh = freshCharacters.FirstOrDefault(c => c.Id == id);
            if (fresh is not null)
                window.UpdateCharacter(fresh);
        }
    }

    public void RefreshEquippedTraits(Character? character = null)
    {
        var active = GetActiveCharacter.Execute();
        if (character is not null && character.Id != active?.Id)
        {
            Log.Debug("[STS] RefreshEquippedTraits — fiche inactive ignorée: {0}", character.Name);
            return;
        }

        active = character ?? active;

        Log.Debug("[STS] RefreshEquippedTraits — character param: {0}, resolved: {1}",
            character?.Name ?? "null",
            active?.Name ?? "null");

        if (active is null)
        {
            Log.Debug("[STS] RefreshEquippedTraits — aucun personnage actif, reset traits");
            Engine.SetEquippedTraits([]);
            return;
        }

        Log.Debug("[STS] RefreshEquippedTraits — rang: {0}, traits équipés: {1}, trait origine: {2}",
            active.RankKey,
            active.EquippedTraitIds.Count,
            active.OriginTraitId ?? "null");

        if (_sessionResetGuard.ShouldReset(active.Id, active.RankKey, Engine.CurrentRank))
        {
            Engine.ChangeRank(active.RankKey);
            // Sinon le palier forcé du dernier jet resterait affiché pour le nouveau personnage.
            Engine.PalierOverride = null;
            _rollTimeout.Reset();
        }

        var traits = CharacterTraits.Resolve(active, TraitRepository);

        Log.Debug("[STS] RefreshEquippedTraits — {0} trait(s) résolus: [{1}]",
            traits.Count,
            string.Join(", ", traits.Select(t => t.Name)));

        Engine.SetEquippedTraits(traits);

        Log.Debug("[STS] RefreshEquippedTraits — terminé, rang engine: {0}, palier: {1}",
            Engine.CurrentRank.Label,
            Engine.EffectivePalier);
    }

    // ------------------------------------------------------------------ Roll

    public void StartRoll(RollAction? action)
    {
        if (Engine.State == EngineState.WaitingDice) return;

        RequestedActionName = action?.Name;
        Engine.PalierOverride = null;
        if (action != null)
        {
            var active = GetActiveCharacter.Execute();
            if (active != null)
                Engine.PalierOverride = EvaluateRequirements(action, active);
        }

        if (Configuration.RollSource == RollSource.GameRandom)
        {
            if (action != null) Engine.BeginRoll(action);
            else Engine.BeginRoll();
            _rollTimeout.Start(RollTimeoutKind.Roll);
            SendRaw("/random");
        }
        else
        {
            if (action != null) Engine.Roll(action);
            else Engine.Roll();
            OnRollComplete();
        }
    }

    private int? EvaluateRequirements(RollAction action, Character character)
    {
        foreach (var req in action.Requirements)
        {
            switch (req)
            {
                case ActionRequirementType.Weapon:
                    var equipped = character.EquippedWeapons.ToList();
                    if (equipped.Count == 0 || equipped.All(w => character.IsWeaponUnmastered(w)))
                        return 8;
                    break;
            }
        }
        return null;
    }

    public void StartReroll()
    {
        if (Engine.State == EngineState.WaitingDice) return;
        if (_rollTimeout.IsRerollBlocked) { PrintInfo("Relancez d'abord l'action."); return; }
        if (!Engine.HasRolled) { PrintInfo("Aucun jet en cours."); return; }
        if (Engine.RerollsLeft <= 0) { PrintInfo("Plus de rerolls disponibles."); return; }

        RequestedActionName = Engine.LastResult?.Action?.Name;

        if (Configuration.RollSource == RollSource.GameRandom)
        {
            Engine.BeginReroll();
            _rollTimeout.Start(RollTimeoutKind.Reroll);
            SendRaw("/random");
        }
        else
        {
            Engine.Reroll();
            OnRollComplete();
        }
    }

    /// <summary>Commence un nouvel event et réinitialise le délai de /random.</summary>
    public void ResetEvent()
    {
        Engine.ResetEvent();
        _rollTimeout.Reset();
    }

    // ------------------------------------------------------------------ Interception /random

    private void OnChatMessage(IHandleableChatMessage message)
    {
        if (Configuration.RollSource != RollSource.GameRandom)
        {
            Log.Debug($"[STS] Skip — RollSource={Configuration.RollSource}");
            return;
        }
        if (Engine.State != EngineState.WaitingDice)
        {
            Log.Debug($"[STS] Skip — EngineState={Engine.State}");
            return;
        }

        if (!RandomRollReader.TryRead(
                message.LogKind == XivChatType.RandomNumber,
                message.SourceKind == XivChatRelationKind.LocalPlayer,
                message.Message.TextValue,
                out var value))
            return;

        Log.Debug($"[STS] /random reçu : {value:D3}");

        if (Engine.ReceiveRandom(value))
            Plugin.Framework.RunOnTick(OnRollComplete);
    }

    // ------------------------------------------------------------------ Résultat

    private void OnRollComplete()
    {
        _rollTimeout.Complete();
        PrintStyledLocal();
        if (Configuration.EchoToChat && Engine.LastResult is { } result)
            SendToChannel(
                Configuration.ChatChannel,
                RollMessage.Build(Engine.CurrentRank.Label, Engine.Modifier, result));
    }

    // ------------------------------------------------------------------ Affichage

    private void PrintStyledLocal()
    {
        if (Engine.LastResult is not { } result) return;

        var rank = Engine.CurrentRank;
        var localPlayer = Plugin.ObjectTable.LocalPlayer;
        var player = localPlayer?.Name.TextValue ?? "???";

        const ushort ColGreen = 43;
        const ushort ColGrey = 4;
        const ushort ColRed = 17;
        const ushort ColGold = 559;
        const ushort ColWhite = 1;

        var sb = new SeStringBuilder();

        sb.AddUiForeground(ColWhite);
        sb.AddText(player);
        sb.AddUiForegroundOff();
        sb.AddText(" ");

        sb.AddUiForeground(ColGold);
        var actionLabel = result.Action != null ? $" — {result.Action.Name}" : "";
        sb.AddText($"[{rank.Label}{actionLabel} · palier {result.Palier}+]");
        sb.AddUiForegroundOff();
        sb.AddText("  ");

        for (var i = 0; i < result.Chosen.Values.Length; i++)
        {
            var val = result.Chosen.Values[i];
            var suc = val >= result.Palier;
            if (i > 0) sb.AddText(" · ");
            sb.AddUiForeground(suc ? ColGreen : ColGrey);
            sb.AddText(DiceSet.Display(val));
            sb.AddUiForegroundOff();
        }

        sb.AddText("  →  ");

        if (result.TraitEffects.BonusSuccesses > 0 || result.TraitEffects.MalusSuccesses > 0)
        {
            sb.AddUiForeground(ColGrey);
            sb.AddText($"({result.RawSuccesses} dés");
            if (result.TraitEffects.BonusSuccesses > 0)
                sb.AddText($" +{result.TraitEffects.BonusSuccesses} traits ({string.Join(", ", result.TraitEffects.BonusTraitNames)})");
            if (result.TraitEffects.MalusSuccesses > 0)
                sb.AddText($" -{result.TraitEffects.MalusSuccesses} malus ({string.Join(", ", result.TraitEffects.MalusTraitNames)})");
            sb.AddText(")  →  ");
            sb.AddUiForegroundOff();
        }

        ushort resCol = result.Successes == 0 ? ColRed : result.Successes >= 2 ? ColGreen : ColWhite;
        sb.AddUiForeground(resCol);
        sb.AddText(result.Successes == 0 ? "Échec total" : result.Successes == 1 ? "1 succès" : $"{result.Successes} succès");
        sb.AddUiForegroundOff();

        var rrLeft = Engine.RerollsLeft;
        if (rrLeft > 0)
        {
            sb.AddUiForeground(ColGrey);
            sb.AddText($"  ({rrLeft} reroll{(rrLeft > 1 ? "s" : "")} restant{(rrLeft > 1 ? "s" : "")})");
            sb.AddUiForegroundOff();
        }

        ChatGui.Print(new XivChatEntry
        {
            Type = XivChatType.SystemMessage,
            Name = SeString.Empty,
            Message = sb.Build(),
        });
    }

    private void PrintInfo(string msg)
    {
        ChatGui.Print(new XivChatEntry
        {
            Type = XivChatType.SystemMessage,
            Name = SeString.Empty,
            Message = new SeStringBuilder().AddText($"[STS] {msg}").Build(),
        });
    }

    // ------------------------------------------------------------------ Quickbar

    public void ToggleQuickbar() => GetQuickbar().Toggle();

    /// <summary>Ouvre le choix des actions affichées.</summary>
    public void OpenActionPicker() => actionsWindow.IsOpen = true;

    private QuickbarWindow GetQuickbar()
    {
        if (quickbarWindow is null)
        {
            quickbarWindow = new QuickbarWindow(this);
            windowSystem.AddWindow(quickbarWindow);
        }

        return quickbarWindow;
    }

    // ------------------------------------------------------------------ Chat natif

    private static unsafe void SendToChannel(string channel, string message)
    {
        var uiModule = UIModule.Instance();
        if (uiModule == null) { Log.Warning("[STS] UIModule introuvable."); return; }

        var fullMessage = string.IsNullOrEmpty(channel) ? message : $"/{channel} {message}";
        var bytes = Encoding.UTF8.GetBytes(fullMessage);
        var utf8String = new Utf8String();
        fixed (byte* ptr = bytes) utf8String.SetString(ptr);
        uiModule->ProcessChatBoxEntry(&utf8String);
        utf8String.Dtor();
    }

    private static unsafe void SendRaw(string command)
    {
        var uiModule = UIModule.Instance();
        if (uiModule == null) return;

        var bytes = Encoding.UTF8.GetBytes(command);
        var utf8String = new Utf8String();
        fixed (byte* ptr = bytes) utf8String.SetString(ptr);
        uiModule->ProcessChatBoxEntry(&utf8String);
        utf8String.Dtor();
    }

    // ------------------------------------------------------------------ UI

    private void DrawUi()
    {
        if (Engine.State == EngineState.WaitingDice && _rollTimeout.TryExpire())
            Engine.CancelPendingRoll();

        QuickbarDraft.Update();

        // Traiter la file de textures à libérer (fil UI uniquement)
        CharacterImages.ProcessDisposeQueue();
        windowSystem.Draw();
    }
    public void ToggleMainUi() => mainWindow.Toggle();
    public void ToggleConfigUi() => configWindow.Toggle();

    public void SaveRank(RankKey rankKey)
    {
        Configuration.LastRank = rankKey.ToString();
        Configuration.Save();
    }
}
