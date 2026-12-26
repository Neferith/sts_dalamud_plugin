using System.IO;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Character.DataSources;
using Sts.Domain.Dice;
using STSPlugin.CharacterUseCases;
using Sts.Domain.DataSource;
using Sts.Domain.Repository;
using STSPlugin.Repository;
using STSPlugin.Auth;
using STSPlugin.UseCases.Auth;
using STSPlugin.Decorators;

namespace STSPlugin;

/// <summary>
/// Implémentation principale de <see cref="IPluginFactory"/>.
/// Tous les services sont des singletons — créés à la première demande et réutilisés ensuite.
///
/// Stratégie du repository personnages :
/// - Mode Remote + authentifié → <see cref="RemoteCharacterRepository"/> (fiches API)
/// - Mode Remote + non authentifié → <see cref="LocalCharacterRepository"/> (fiches locales)
/// - Mode Local → <see cref="LocalCharacterRepository"/> (fiches locales)
/// Les deux sets de fiches sont indépendants — pas de fusion.
/// </summary>
public class MainDiContainer : IPluginFactory
{
    private readonly Configuration _config;
    private readonly string _assemblyDir;
    private readonly string _configDir;
    private readonly IPluginLog _log;

    public CharacterStore CharacterStore { get; init; }


    private AuthState? _authState;
    private ILoginUseCase? _login;
    private ILogoutUseCase? _logout;
    private IGetTokenUseCase? _getToken;

    // --- Infrastructure ---
    private StsEngine? _engine;
    private IDataSource? _dataSource;
    private ICharacterRepository? _characterRepository;
    private TraitRepository? _traitRepository;
    private JobRepository? _jobRepository;
    private ActionRepository? _actionRepository;
    private AbilityRepository? _abilityRepository;

    // --- Use cases personnages (domain) ---
    private IGetAllCharactersUseCase? _getAllCharacters;
    private ICreateCharacterUseCase? _createCharacter;
    private IUpdateCharacterUseCase? _updateCharacter;
    private IDeleteCharacterUseCase? _deleteCharacter;

    // --- Use cases personnages (plugin-specific, sync) ---
    private GetActiveCharacterUseCase? _getActiveCharacter;
    private SetActiveCharacterUseCase? _setActiveCharacter;

    // --- Use cases traits / job ---
    private SetJobUseCase? _setJob;
    private SetOriginTraitUseCase? _setOriginTrait;
    private EquipTraitUseCase? _equipTrait;
    private UnequipTraitUseCase? _unequipTrait;

    // --- Use cases actions ---
    private GetActionsForCharacterUseCase? _getActionsForCharacter;
    private CreateCustomActionUseCase? _createCustomAction;
    private DeleteCustomActionUseCase? _deleteCustomAction;

    // --- Use cases compétences ---
    private EquipAbilityUseCase? _equipAbility;
    private UnequipAbilityUseCase? _unequipAbility;
    private SetSkillPointsUseCase? _setSkillPoints;

    // --- Use cases certifications ---
    private AddCertificationUseCase? _addCertification;
    private RemoveCertificationUseCase? _removeCertification;

    // --- Use cases inventaire ---
    private AddInventoryItemUseCase? _addInventoryItem;
    private RemoveInventoryItemUseCase? _removeInventoryItem;
    private SetItemSlotUseCase? _setItemSlot;
    private ReorderInventoryUseCase? _reorderInventory;
    private SetItemIconUseCase? _setItemIcon;

    public MainDiContainer(
        CharacterStore characterStore,
        Configuration config,
        IDalamudPluginInterface pluginInterface,
        IPluginLog log)
    {
        _config = config;
        _assemblyDir = pluginInterface.AssemblyLocation.DirectoryName!;
        _configDir = pluginInterface.GetPluginConfigDirectory();
        _log = log;
        CharacterStore = characterStore;
    }

    // ── Moteur ────────────────────────────────────────────────────────────────

    public StsEngine MakeEngine()
        => _engine ??= StsEngine.CreateDefault(new DalamudStsLogger(_log));

    // ── DataSource ────────────────────────────────────────────────────────────

    public IDataSource MakeDataSource()
        => _dataSource ??= CreateDataSource();

    /// <summary>Provenance des règles du site, ou null si elles viennent seulement de ce PC.</summary>
    public DataOrigin? RulesOrigin => (_dataSource as CachedDataSource)?.Origin;

    /// <summary>
    /// Crée une source de règles selon la configuration, sans remplacer celle en service.
    /// En « Ce PC seulement », le site n'est jamais interrogé.
    /// </summary>
    public IDataSource CreateDataSource()
    {
        var local = new LocalJsonDataSource(Path.Combine(_assemblyDir, "data.json"));
        if (_config.DataSourceMode == ConfigDomain.DataSourceMode.Local)
            return local;

        return new CachedDataSource(
            new RemoteJsonDataSource(_config.DataUrl),
            local,
            Path.Combine(_configDir, "data_cache.json"),
            new DalamudStsLogger(_log));
    }

    /// <summary>Met une source de règles en service, et oublie tout ce qui gardait les anciennes règles.</summary>
    /// <param name="dataSource">Source déjà chargée.</param>
    public void UseDataSource(IDataSource dataSource)
    {
        _dataSource = dataSource;
        _traitRepository = null;
        _jobRepository = null;
        _actionRepository = null;
        _abilityRepository = null;
        // Use cases construits avec ces repositories
        _setJob = null;
        _setOriginTrait = null;
        _equipTrait = null;
        _equipAbility = null;
        _getActionsForCharacter = null;
    }

    // ── Repository personnages ────────────────────────────────────────────────

    /// <summary>
    /// Retourne le repository de personnages actif selon le mode et l'état d'authentification.
    /// - Remote + authentifié → <see cref="RemoteCharacterRepository"/>
    /// - Sinon → <see cref="LocalCharacterRepository"/>
    /// </summary>
    public ICharacterRepository MakeCharacterRepository()
    {
        if (_characterRepository != null) return _characterRepository;

        var useRemote = _config.DataSourceMode == ConfigDomain.DataSourceMode.Remote
                     && MakeAuthState().IsAuthenticated;

        if (useRemote)
        {
            _characterRepository = new RemoteCharacterRepository(
                _config.ApiBaseUrl, MakeGetToken(), MakeAuthState());
        }
        else
        {
            _characterRepository = new LocalCharacterRepository(
                Path.Combine(_configDir, "characters"));
        }

        return _characterRepository;
    }

    /// <summary>Indique que les fiches viennent du site, et non de ce PC.</summary>
    public bool UsesSiteCharacters => MakeCharacterRepository() is RemoteCharacterRepository;

    // ── Stockage images portraits ─────────────────────────────────────────────

    private ICharacterImageStorage? _characterImageStorage;
    private IUploadCharacterImageUseCase? _uploadCharacterImage;

    /// <summary>
    /// Retourne le stockage d'images actif selon le mode et l'état d'authentification.
    /// - Remote + authentifié → <see cref="RemoteCharacterImageStorage"/> (HTTP API)
    /// - Sinon → <see cref="LocalCharacterImageStorage"/> (fichiers locaux)
    /// </summary>
    public ICharacterImageStorage MakeCharacterImageStorage()
    {
        if (_characterImageStorage != null) return _characterImageStorage;

        var useRemote = _config.DataSourceMode == ConfigDomain.DataSourceMode.Remote
                     && MakeAuthState().IsAuthenticated;

        if (useRemote)
        {
            _characterImageStorage = new RemoteCharacterImageStorage(
                _config.ApiBaseUrl, MakeGetToken());
        }
        else
        {
            _characterImageStorage = new LocalCharacterImageStorage(_configDir);
        }

        return _characterImageStorage;
    }

    /// <summary>
    /// Retourne le use case d'upload de portrait, construit avec le repository
    /// de fiches et le stockage d'images du mode courant.
    /// </summary>
    public IUploadCharacterImageUseCase MakeUploadCharacterImage()
        => _uploadCharacterImage ??= new UploadCharacterImageUseCase(
            MakeCharacterRepository(), MakeCharacterImageStorage());

    /// <summary>
    /// Invalide le repository de personnages et tous les use cases qui en dépendent.
    /// À appeler quand l'état de connexion change (login/logout) ou lors d'un changement
    /// de mode Local ↔ Remote depuis les Settings.
    /// </summary>
    public void ReloadCharacterRepository()
    {
        _characterRepository = null;
        _characterImageStorage = null;
        _uploadCharacterImage = null;
        _getAllCharacters = null;
        _createCharacter = null;
        _updateCharacter = null;
        _deleteCharacter = null;
        _getActiveCharacter = null;
        _setActiveCharacter = null;
        // Use cases dépendants du character repository
        _setJob = null;
        _setOriginTrait = null;
        _equipTrait = null;
        _unequipTrait = null;
        _createCustomAction = null;
        _deleteCustomAction = null;
        _equipAbility = null;
        _unequipAbility = null;
        _setSkillPoints = null;
        _addCertification = null;
        _removeCertification = null;
        _addInventoryItem = null;
        _removeInventoryItem = null;
        _setItemSlot = null;
        _reorderInventory = null;
        _setItemIcon = null;
    }

    // ── Repositories données de référence ─────────────────────────────────────

    public TraitRepository MakeTraitRepository()
        => _traitRepository ??= new DefaultTraitRepository(MakeDataSource());

    public JobRepository MakeJobRepository()
        => _jobRepository ??= new DefaultJobRepository(MakeDataSource());

    public ActionRepository MakeActionRepository()
        => _actionRepository ??= new DefaultActionRepository(MakeDataSource());

    public AbilityRepository MakeAbilityRepository()
        => _abilityRepository ??= new DefaultAbilityRepository(MakeDataSource());

    // ── Use cases personnages (STS.Domain.Character) ──────────────────────────

    public IGetAllCharactersUseCase MakeGetAllCharacters()
        => _getAllCharacters ??= new StoreUpdatingGetAllCharactersUseCase(
            new GetAllCharactersUseCase(MakeCharacterRepository()), CharacterStore, _config);

    public ICreateCharacterUseCase MakeCreateCharacter()
        => _createCharacter ??= new CreateCharacterUseCase(MakeCharacterRepository());

    public IUpdateCharacterUseCase MakeUpdateCharacter()
        => _updateCharacter ??= new UpdateCharacterUseCase(MakeCharacterRepository());

    public IDeleteCharacterUseCase MakeDeleteCharacter()
        => _deleteCharacter ??= new DeleteCharacterWithImageUseCase(
            new DeleteCharacterUseCase(MakeCharacterRepository()),
            MakeCharacterImageStorage(),
            (id, ex) => _log.Warning(ex, "[STS] Échec suppression portrait pour {0}", id));

    // ── Use cases personnages (plugin-specific, sync) ─────────────────────────

    public GetActiveCharacterUseCase MakeGetActiveCharacter()
        => _getActiveCharacter ??= new DefaultGetActiveCharacterUseCase(CharacterStore);

    public SetActiveCharacterUseCase MakeSetActiveCharacter()
        => _setActiveCharacter ??= new DefaultSetActiveCharacterUseCase(
             _config,  CharacterStore);
    // ── Use cases traits / job ────────────────────────────────────────────────

    public SetJobUseCase MakeSetJob()
        => _setJob ??= new DefaultSetJobUseCase(MakeCharacterRepository(), MakeJobRepository());

    public SetOriginTraitUseCase MakeSetOriginTrait()
        => _setOriginTrait ??= new DefaultSetOriginTraitUseCase(MakeCharacterRepository(), MakeTraitRepository());

    public EquipTraitUseCase MakeEquipTrait()
        => _equipTrait ??= new DefaultEquipTraitUseCase(MakeCharacterRepository(), MakeTraitRepository());

    public UnequipTraitUseCase MakeUnequipTrait()
        => _unequipTrait ??= new DefaultUnequipTraitUseCase(MakeCharacterRepository());

    // ── Use cases actions ─────────────────────────────────────────────────────

    public GetActionsForCharacterUseCase MakeGetActionsForCharacter()
        => _getActionsForCharacter ??= new DefaultGetActionsForCharacterUseCase(MakeActionRepository());

    public CreateCustomActionUseCase MakeCreateCustomAction()
        => _createCustomAction ??= new DefaultCreateCustomActionUseCase(MakeCharacterRepository());

    public DeleteCustomActionUseCase MakeDeleteCustomAction()
        => _deleteCustomAction ??= new DefaultDeleteCustomActionUseCase(MakeCharacterRepository());

    // ── Use cases compétences ─────────────────────────────────────────────────

    public EquipAbilityUseCase MakeEquipAbility()
        => _equipAbility ??= new DefaultEquipAbilityUseCase(MakeCharacterRepository(), MakeAbilityRepository());

    public UnequipAbilityUseCase MakeUnequipAbility()
        => _unequipAbility ??= new DefaultUnequipAbilityUseCase(MakeCharacterRepository());

    public SetSkillPointsUseCase MakeSetSkillPoints()
        => _setSkillPoints ??= new DefaultSetSkillPointsUseCase(MakeCharacterRepository());

    // ── Use cases certifications ──────────────────────────────────────────────

    public AddCertificationUseCase MakeAddCertification()
        => _addCertification ??= new DefaultAddCertificationUseCase(MakeCharacterRepository());

    public RemoveCertificationUseCase MakeRemoveCertification()
        => _removeCertification ??= new DefaultRemoveCertificationUseCase(MakeCharacterRepository());

    // ── Use cases inventaire ──────────────────────────────────────────────────

    public AddInventoryItemUseCase MakeAddInventoryItem()
        => _addInventoryItem ??= new DefaultAddInventoryItemUseCase(MakeCharacterRepository());

    public RemoveInventoryItemUseCase MakeRemoveInventoryItem()
        => _removeInventoryItem ??= new DefaultRemoveInventoryItemUseCase(MakeCharacterRepository());

    public SetItemSlotUseCase MakeSetItemSlot()
        => _setItemSlot ??= new DefaultSetItemSlotUseCase(MakeCharacterRepository());

    public ReorderInventoryUseCase MakeReorderInventory()
        => _reorderInventory ??= new DefaultReorderInventoryUseCase(MakeCharacterRepository());

    public SetItemIconUseCase MakeSetItemIcon()
        => _setItemIcon ??= new DefaultSetItemIconUseCase(MakeCharacterRepository());

    // ── Auth ──────────────────────────────────────────────────────────────────

    /// <summary>État d'authentification partagé — singleton.</summary>
    public AuthState MakeAuthState()
        => _authState ??= new AuthState();

    /// <summary>Cas d'usage : connexion joueur.</summary>
    public ILoginUseCase MakeLogin()
        => _login ??= new LoginUseCase(MakeAuthState(), _config);

    /// <summary>Cas d'usage : déconnexion joueur.</summary>
    public ILogoutUseCase MakeLogout()
        => _logout ??= new LogoutUseCase(MakeAuthState());

    /// <summary>Cas d'usage : obtenir un token valide (renouvelle si expiré).</summary>
    public IGetTokenUseCase MakeGetToken()
        => _getToken ??= new GetTokenUseCase(MakeAuthState(), _config, MakeLogin());
}
