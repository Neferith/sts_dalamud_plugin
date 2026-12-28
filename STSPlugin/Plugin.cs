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

    // --- use cases traits ---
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

    // --- use cases certifications ---
    public AddCertificationUseCase AddCertification { get; private set; }
    public RemoveCertificationUseCase RemoveCertification { get; private set; }

    // --- use cases inventaire ---
    public SaveInventoryItemUseCase SaveInventoryItem { get; private set; }
    public RemoveInventoryItemUseCase RemoveInventoryItem { get; private set; }
    public ChangeItemQuantityUseCase ChangeItemQuantity { get; private set; }
    public SetItemSlotUseCase SetItemSlot { get; private set; }
    public ReorderInventoryUseCase ReorderInventory { get; private set; }
    public SetItemIconUseCase SetItemIcon { get; private set; }

    private readonly WindowSystem windowSystem = new("STSPlugin");
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    private readonly ActionsWindow actionsWindow;
    private QuickbarWindow? quickbarWindow;

    private readonly Dictionary<Guid, SheetWindow> _sheetWindows = new();

    /// <summary>Service de chargement et cache des portraits de personnages.</summary>
    public CharacterImageService CharacterImages { get; private set; }

    /// <summary>Composants graphiques partagés par les fenêtres.</summary>
    public Widgets Widgets { get; }

    private readonly LastRollChoices _lastRollChoices = new();
    private IReadOnlyList<Trait> _ownedTraits = [];
    private IReadOnlyDictionary<string, string> _eventValues = new Dictionary<string, string>();

    /// <summary>Postures actives et utilisations comptées du personnage joué.</summary>
    public CombatSession Combat { get; } = new();

    private readonly RollTimeout _rollTimeout = new(TimeProvider.System);
    private readonly RandomCooldown _randomCooldown = new(TimeProvider.System);
    private readonly SessionResetGuard _sessionResetGuard = new();
    private readonly CharacterImageUrlTracker _imageUrlTracker = new();

    /// <summary>Pourquoi aucun jet ne peut partir en ce moment, ou null.</summary>
    public string? LaunchObstacle
        => Engine.State == EngineState.WaitingDice ? "En attente du /random."
            : IsCoolingDown ? "Une seconde entre deux jets."
            : null;

    private bool IsCoolingDown => Configuration.RollSource == RollSource.GameRandom && _randomCooldown.IsActive;

    /// <summary>Indique que le /random attendu est resté sans réponse.</summary>
    public bool HasNoResponse => _rollTimeout.HasNoResponse;

    /// <summary>Indique qu'un jet initial expiré interdit le reroll.</summary>
    public bool IsRerollBlocked => _rollTimeout.IsRerollBlocked;

    /// <summary>Nom de l'action du dernier jet demandé, ou null pour un jet libre.</summary>
    public string? RequestedActionName { get; private set; }

    /// <summary>Traits actifs du personnage, passifs compris, avec les seuls effets qui valent pour l'event en cours.</summary>
    public IReadOnlyList<Trait> EquippedTraits { get; private set; } = [];

    /// <summary>État du jet, lu par la zone de résultat et la barre de raccourcis.</summary>
    internal DiceCardInput DiceCardInput => new(
        Engine.State,
        Engine.LastResult,
        RequestedActionName,
        HasNoResponse,
        IsRerollBlocked,
        Engine.EffectivePalier,
        Engine.RerollsLeft,
        Engine.RerollsTotal,
        Engine.ActionRerolls,
        Engine.PendingFirstSet,
        FindReplacement(),
        Engine.PendingReplacement?.Faces,
        IsCoolingDown);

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

        // --- Use cases traits ---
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

        // --- Use cases certifications ---
        AddCertification = factory.MakeAddCertification();
        RemoveCertification = factory.MakeRemoveCertification();

        // --- Use cases inventaire ---
        SaveInventoryItem = factory.MakeSaveInventoryItem();
        RemoveInventoryItem = factory.MakeRemoveInventoryItem();
        ChangeItemQuantity = factory.MakeChangeItemQuantity();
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
            Framework.RunOnTick(() => RefreshEquippedTraits());
        };

        _factory.CharacterStore.OnListChanged += () =>
        {
            Framework.RunOnTick(() =>
            {
                var currentUrls = _factory.CharacterStore.All.ToDictionary(c => c.Id, c => c.ImageUrl);
                foreach (var id in _imageUrlTracker.Update(currentUrls))
                    CharacterImages.Invalidate(id);

                // Enregistrer une fiche supprimée la recréerait sur le site.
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
            HelpMessage = "Ouvre/ferme l'interface STS. \"/sts roll\" lance les dés. \"/sts roll <id>\" lance une action, \"/sts roll attaque magique\" la précise. \"/sts quickbar\" ouvre la barre."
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
        SetOriginTrait = _factory.MakeSetOriginTrait();
        EquipTrait = _factory.MakeEquipTrait();
        UnequipTrait = _factory.MakeUnequipTrait();
        GetActionsForCharacter = _factory.MakeGetActionsForCharacter();
        CreateCustomAction = _factory.MakeCreateCustomAction();
        DeleteCustomAction = _factory.MakeDeleteCustomAction();
        EquipAbility = _factory.MakeEquipAbility();
        UnequipAbility = _factory.MakeUnequipAbility();
        AddCertification = _factory.MakeAddCertification();
        RemoveCertification = _factory.MakeRemoveCertification();
        SaveInventoryItem = _factory.MakeSaveInventoryItem();
        RemoveInventoryItem = _factory.MakeRemoveInventoryItem();
        ChangeItemQuantity = _factory.MakeChangeItemQuantity();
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
                    RollFromCommand(args.Trim().Split(' ', 2)[1].Trim());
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
            case "config":
                configWindow.Toggle();
                break;
            default:
                ToggleMainUi();
                break;
        }
    }

    private void RollFromCommand(string arguments)
    {
        var active = GetActiveCharacter.Execute();
        var command = RollCommand.Parse(arguments, active is null ? [] : GetActionsForCharacter.GetAll(active));
        if (command.Action is not { } action)
        {
            PrintInfo($"Action inconnue : {arguments}");
            return;
        }

        var choice = RollChoice.Create(action, ActionRepository.Catalog, EquippedTraits, lastLabel: null);
        var option = choice is null ? null : RollCommand.FindOption(choice, command.Precision);
        if (choice is not null && option is null)
        {
            PrintInfo(RollCommand.AskMessage(action, choice));
            return;
        }

        if (LaunchObstacle is { } obstacle)
        {
            PrintInfo(obstacle);
            return;
        }

        mainWindow.IsOpen = true;
        if (option is not null) StartChosenRoll(option);
        else StartRoll(RollChoice.Ready(action, ActionRepository.Catalog));
    }

    /// <summary>Ouvre la fiche d'un personnage sur son inventaire.</summary>
    /// <param name="characterId">Identifiant du personnage.</param>
    public void OpenInventory(Guid characterId)
    {
        OpenSheet(characterId);
        _sheetWindows[characterId].ShowInventory();
    }

    /// <summary>Ouvre la fiche d'un personnage, ou la ramène avec son brouillon.</summary>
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

    /// <summary>Met le rang et les traits du personnage actif dans le moteur.</summary>
    private void RefreshEquippedTraits()
    {
        var active = GetActiveCharacter.Execute();
        if (active is null)
        {
            Log.Debug("[STS] RefreshEquippedTraits — aucun personnage actif, reset traits");
            SetEquippedTraits([]);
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

        var traits = CharacterTraits.Resolve(
            active, TraitRepository, ActionRepository.Catalog, new DalamudStsLogger(Log));

        Log.Debug("[STS] RefreshEquippedTraits — {0} trait(s) résolus: [{1}]",
            traits.Count,
            string.Join(", ", traits.Select(t => t.Name)));

        Combat.Follow(active.Id, traits);
        SetEquippedTraits(traits);

        Log.Debug("[STS] RefreshEquippedTraits — terminé, rang engine: {0}, palier: {1}",
            Engine.CurrentRank.Label,
            Engine.EffectivePalier);
    }

    private void SetEquippedTraits(IReadOnlyList<Trait> traits)
    {
        _ownedTraits = traits;
        EquippedTraits = ApplySituation(Combat.ActiveTraits);
        Engine.SetEquippedTraits(EquippedTraits, ApplySituation(Combat.RerollTraits));
    }

    private IReadOnlyList<Trait> ApplySituation(IReadOnlyCollection<string> activeIds)
        => EventConditions.Apply(Stances.Apply(_ownedTraits, activeIds), ActionRepository.Catalog, _eventValues);

    // ------------------------------------------------------------------ Combat

    /// <summary>Prépare les traits que le personnage actif peut déclarer.</summary>
    /// <returns>Une ligne par trait qui se déclare.</returns>
    public IReadOnlyList<StanceRow> GetStances() => StanceRow.Create(_ownedTraits, Combat);

    /// <summary>Donne les traits qui permettent d'offrir un reroll à un allié.</summary>
    /// <returns>Les traits du personnage actif.</returns>
    public IReadOnlyList<Trait> GetRerollGifts()
        => _ownedTraits
            .Where(trait => trait.Effects?.Any(effect => effect.Type == TraitEffectType.OfferReroll) == true)
            .ToList();

    /// <summary>Retrouve ce qui se compte pour le personnage actif.</summary>
    /// <returns>Ses traits et compétences limités.</returns>
    public IReadOnlyList<LimitedUse> GetLimitedUses()
        => GetActiveCharacter.Execute() is { } active ? LimitedUse.Of(active, _ownedTraits, AbilityRepository) : [];

    /// <summary>Active ou coupe un trait qui se déclare.</summary>
    /// <param name="traitId">Identifiant du trait.</param>
    /// <param name="isActive">Vrai pour l'activer.</param>
    public void SetStance(string traitId, bool isActive)
    {
        if (_ownedTraits.FirstOrDefault(trait => trait.Id == traitId) is not { } owned) return;

        Combat.Declare(owned, isActive);
        SetEquippedTraits(_ownedTraits);
    }

    /// <summary>Commence un combat. Les rerolls et le jet affiché ne changent pas.</summary>
    public void StartCombat()
    {
        Combat.StartCombat();
        SetEquippedTraits(_ownedTraits);
    }

    // ------------------------------------------------------------------ Roll

    /// <summary>Entraînement en cours : se battre sans arme maîtrisée garde le palier normal.</summary>
    public bool IsTraining { get; set; }

    /// <summary>Lit les points et les armes d'un personnage avec les règles chargées.</summary>
    /// <param name="character">Fiche.</param>
    /// <returns>Ses points et ses armes.</returns>
    public CharacterSkills GetSkills(Character character) => CharacterSkills.For(character, JobRepository);

    /// <summary>Écrit le libellé du bouton d'une action.</summary>
    /// <param name="action">Action affichée.</param>
    /// <returns>Le nom, suivi de trois points si l'action pose une question.</returns>
    public string GetActionLabel(RollAction action) => RollChoice.ButtonLabel(action, ActionRepository.Catalog);

    /// <summary>Lance une action, ou rend la question à poser si elle ne dit pas tout.</summary>
    /// <param name="action">Action cliquée.</param>
    /// <returns>La question, ou null si le jet est parti.</returns>
    public RollChoice? RequestRoll(RollAction action)
    {
        var last = GetActiveCharacter.Execute() is { } active ? _lastRollChoices.Find(active.Id, action.Id) : null;
        var choice = RollChoice.Create(action, ActionRepository.Catalog, EquippedTraits, last);
        if (choice is null)
            StartRoll(RollChoice.Ready(action, ActionRepository.Catalog));
        return choice;
    }

    /// <summary>Lance le jet choisi et le retient pour la prochaine fois.</summary>
    /// <param name="option">Jet choisi.</param>
    public void StartChosenRoll(RollChoiceOption option)
    {
        if (GetActiveCharacter.Execute() is { } active)
            _lastRollChoices.Remember(active.Id, option.Action.Id, option.Label);
        StartRoll(option.Action);
    }

    /// <summary>Lance une action déjà précise, ou un jet libre.</summary>
    /// <param name="action">Action à lancer, ou null.</param>
    public void StartRoll(RollAction? action)
    {
        if (LaunchObstacle is not null) return;

        RequestedActionName = action?.Name;
        Engine.PalierOverride = null;
        if (action != null)
        {
            var active = GetActiveCharacter.Execute();
            if (active != null)
                Engine.PalierOverride = WeaponRules.ForcedPalier(action, GetSkills(active), IsTraining);
        }

        if (Configuration.RollSource == RollSource.GameRandom)
        {
            if (action != null) Engine.BeginRoll(action);
            else Engine.BeginRoll();
            _rollTimeout.Start(RollTimeoutKind.Roll);
            SendRandom("/random");
        }
        else
        {
            if (action != null) Engine.Roll(action);
            else Engine.Roll();
            _rollTimeout.Complete();
            OnRollComplete();
        }
    }

    public void StartReroll()
    {
        if (LaunchObstacle is not null) return;
        if (_rollTimeout.IsRerollBlocked) { PrintInfo("Relancez d'abord l'action."); return; }
        if (!Engine.HasRolled) { PrintInfo("Aucun jet en cours."); return; }
        if (!Engine.CanReroll) { PrintInfo("Plus de rerolls disponibles."); return; }

        RequestedActionName = Engine.LastResult?.Action?.Name;

        if (Configuration.RollSource == RollSource.GameRandom)
        {
            Engine.BeginReroll();
            _rollTimeout.Start(RollTimeoutKind.Reroll);
            SendRandom("/random");
        }
        else
        {
            Engine.Reroll();
            _rollTimeout.Complete();
            OnRollComplete();
        }
    }

    /// <summary>Cherche un dé qui peut remplacer le jet affiché : jet raté, et trait encore utilisable.</summary>
    private ReplacementOffer? FindReplacement()
        => _rollTimeout.IsRerollBlocked
            ? null
            : ReplacementRules.Find(EquippedTraits, Engine.LastResult)
                .Where(offer => LimitedUse.Of(offer.Trait) is not { } use || Combat.Remaining(use) > 0)
                .Select(offer => new ReplacementOffer(offer.Trait.Id, offer.Trait.Name.Trim(), offer.Faces))
                .FirstOrDefault();

    /// <summary>Lance le dé qui remplace un jet raté.</summary>
    public void StartReplacement()
    {
        if (LaunchObstacle is not null || FindReplacement() is not { } offer) return;

        RequestedActionName = Engine.LastResult?.Action?.Name;
        if (Configuration.RollSource == RollSource.GameRandom)
        {
            Engine.BeginReplacement(offer.TraitName, offer.Faces);
            _rollTimeout.Start(RollTimeoutKind.Replacement);
            RequestReplacementRandom(offer.Faces);
        }
        else
        {
            Engine.RollReplacement(offer.TraitName, offer.Faces);
            _rollTimeout.Complete();
            OnRollComplete();
        }
    }

    /// <summary>Demande le dé, et réessaie : le jeu ignore sans rien dire un /random trop proche du précédent.</summary>
    /// <param name="faces">Nombre de faces.</param>
    private void RequestReplacementRandom(int faces)
    {
        if (Engine.PendingReplacement?.Faces != faces) return;

        SendRandom(FormattableString.Invariant($"/random {faces}"));
        Plugin.Framework.RunOnTick(() => RequestReplacementRandom(faces), RandomCooldown.Delay);
    }

    /// <summary>Ce qui a été choisi au début de l'event (ex : « Forestier »), ou un texte vide.</summary>
    public string EventDescription
        => string.Join(", ", _eventValues.Select(chosen => ActionRepository.Catalog.ValueName(chosen.Key, chosen.Value)));

    /// <summary>Prépare un nouvel event pour le personnage actif.</summary>
    /// <returns>Les choix à faire et leurs conséquences.</returns>
    public NewEventDraft CreateNewEvent() => new(ActionRepository.Catalog, Engine.CurrentRank, Stances.Apply(_ownedTraits, []));

    /// <summary>Commence un nouvel event et réinitialise le délai de /random.</summary>
    /// <param name="draft">Event préparé.</param>
    public void StartEvent(NewEventDraft draft)
    {
        _eventValues = new Dictionary<string, string>(draft.Values);
        Combat.StartEvent();
        SetEquippedTraits(_ownedTraits);
        IsTraining = false;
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
        // Compte aussi un /random tapé à la main : le jeu ignorerait celui du plugin juste après.
        if (message.LogKind == XivChatType.RandomNumber && message.SourceKind == XivChatRelationKind.LocalPlayer)
            _randomCooldown.Restart();
        if (Engine.State != EngineState.WaitingDice)
        {
            Log.Debug($"[STS] Skip — EngineState={Engine.State}");
            return;
        }

        if (!RandomRollReader.TryRead(
                message.LogKind == XivChatType.RandomNumber,
                message.SourceKind == XivChatRelationKind.LocalPlayer,
                message.Message.TextValue,
                out var value,
                Engine.PendingReplacement?.Faces))
            return;

        Log.Debug($"[STS] /random reçu : {value:D3}");

        if (!Engine.ReceiveRandom(value)) return;

        if (Engine.PendingFirstSet is { } firstSet)
        {
            _rollTimeout.Restart();
            Plugin.Framework.RunOnTick(() => RequestSecondRandom(firstSet), RandomCooldown.Delay);
        }
        else
        {
            // Tout de suite, pas au prochain tick : un jet lancé entre-temps perdrait son délai, et attendrait sans fin.
            _rollTimeout.Complete();
            Plugin.Framework.RunOnTick(OnRollComplete);
        }
    }

    /// <summary>Demande le second set d'un jet avec avantage ou désavantage, et réessaie jusqu'à la réponse ou l'expiration.</summary>
    /// <param name="firstSet">Premier set du jet qui l'a demandé.</param>
    private void RequestSecondRandom(DiceSet firstSet)
    {
        // Pendant la pause, ce jet a pu être annulé, terminé ou remplacé par un autre.
        if (!ReferenceEquals(Engine.PendingFirstSet, firstSet)) return;

        Log.Debug("[STS] Second /random envoyé au jeu.");
        Plugin.Framework.RunOnTick(() => RequestSecondRandom(firstSet), RandomCooldown.Delay);
        SendRandom("/random");
    }

    // ------------------------------------------------------------------ Résultat

    private void OnRollComplete()
    {
        CountDeclaredTraits();
        PrintStyledLocal();
        if (Configuration.EchoToChat && Engine.LastResult is { } result)
            SendToChannel(
                Configuration.ChatChannel,
                RollMessage.Build(Engine.CurrentRank.Label, Engine.Modifier, result));
    }

    /// <summary>Désarme les traits que le jet a utilisés, et compte le dé qui a remplacé un jet raté.</summary>
    private void CountDeclaredTraits()
    {
        if (Engine.LastResult is not { } result) return;

        if (result.Replacement is { } replacement
            && _ownedTraits.FirstOrDefault(trait => trait.Name.Trim() == replacement.TraitName) is { } owned
            && LimitedUse.Of(owned) is { } use)
            Combat.Use(use);

        Combat.CompleteRoll(EquippedTraits, result);
        SetEquippedTraits(_ownedTraits);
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

        if (result.Replacement is { } die)
        {
            sb.AddUiForeground(ColGreen);
            sb.AddText($"dé {die.Faces} ({die.TraitName}) : {die.Value}");
            sb.AddUiForegroundOff();
        }

        for (var i = 0; result.Replacement is null && i < result.Chosen.Values.Length; i++)
        {
            var val = result.Chosen.Values[i];
            var suc = val >= result.Palier;
            if (i > 0) sb.AddText(" · ");
            sb.AddUiForeground(suc ? ColGreen : ColGrey);
            sb.AddText(DiceSet.Display(val));
            sb.AddUiForegroundOff();
        }

        sb.AddText("  →  ");

        if (result.Replacement is null
            && (result.TraitEffects.BonusSuccesses > 0 || result.TraitEffects.MalusSuccesses > 0 || result.SuccessBonus > 0))
        {
            sb.AddUiForeground(ColGrey);
            sb.AddText($"({result.RawSuccesses} dés");
            if (result.TraitEffects.BonusSuccesses > 0)
                sb.AddText($" +{result.TraitEffects.BonusSuccesses} traits ({string.Join(", ", result.TraitEffects.BonusTraitNames)})");
            if (result.TraitEffects.MalusSuccesses > 0)
                sb.AddText($" -{result.TraitEffects.MalusSuccesses} malus ({string.Join(", ", result.TraitEffects.MalusTraitNames)})");
            if (result.SuccessBonus > 0)
                sb.AddText($" +{result.SuccessBonus} bonus");
            sb.AddText(")  →  ");
            sb.AddUiForegroundOff();
        }

        ushort resCol = result.Successes == 0 ? ColRed : result.Successes >= 2 ? ColGreen : ColWhite;
        sb.AddUiForeground(resCol);
        sb.AddText(result.Successes == 0 ? "Échec total" : result.Successes == 1 ? "1 succès" : $"{result.Successes} succès");
        sb.AddUiForegroundOff();

        var rrLeft = Engine.RerollsLeft;
        if (Engine.CanReroll)
        {
            sb.AddUiForeground(ColGrey);
            sb.AddText($"  ({rrLeft} reroll{(rrLeft > 1 ? "s" : "")} restant{(rrLeft > 1 ? "s" : "")}{RollDisplay.ActionRerolls(Engine.ActionRerolls)})");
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

    /// <summary>Envoie un /random et bloque les jets le temps que le jeu en accepte un autre.</summary>
    /// <param name="command">Commande complète.</param>
    private void SendRandom(string command)
    {
        _randomCooldown.Restart();
        SendRaw(command);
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
