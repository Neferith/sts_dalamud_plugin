using Sts.Domain;
using Sts.Domain.Dice;
using Sts.Domain.Character;
using Sts.Domain.Character.DataSources;
using Sts.Domain.DataSource;
using Sts.Domain.Repository;
using STSPlugin.Auth;
using STSPlugin.CharacterUseCases;
using STSPlugin.UseCases.Auth;

namespace STSPlugin;

/// <summary>
/// Contrat de la factory du plugin.
/// Décrit tous les services instanciables depuis le plugin.
/// Les implémentations décident de la stratégie (singleton, transient...).
/// </summary>
public interface IPluginFactory
{
    // --- Moteur ---
    StsEngine MakeEngine();

    // --- DataSource ---
    IDataSource MakeDataSource();

    // --- Repositories ---
    ICharacterRepository MakeCharacterRepository();
    TraitRepository MakeTraitRepository();
    JobRepository MakeJobRepository();
    ActionRepository MakeActionRepository();
    AbilityRepository MakeAbilityRepository();

    // --- Stockage images portraits ---
    ICharacterImageStorage MakeCharacterImageStorage();

    // --- Use cases personnages ---
    IGetAllCharactersUseCase MakeGetAllCharacters();
    GetActiveCharacterUseCase MakeGetActiveCharacter();
    ICreateCharacterUseCase MakeCreateCharacter();
    IUpdateCharacterUseCase MakeUpdateCharacter();
    IDeleteCharacterUseCase MakeDeleteCharacter();
    SetActiveCharacterUseCase MakeSetActiveCharacter();
    IUploadCharacterImageUseCase MakeUploadCharacterImage();

    // --- Use cases traits / job ---
    SetJobUseCase MakeSetJob();
    SetOriginTraitUseCase MakeSetOriginTrait();
    EquipTraitUseCase MakeEquipTrait();
    UnequipTraitUseCase MakeUnequipTrait();

    // --- Use cases actions ---
    GetActionsForCharacterUseCase MakeGetActionsForCharacter();
    CreateCustomActionUseCase MakeCreateCustomAction();
    DeleteCustomActionUseCase MakeDeleteCustomAction();

    // --- Use cases compétences ---
    EquipAbilityUseCase MakeEquipAbility();
    UnequipAbilityUseCase MakeUnequipAbility();
    SetSkillPointsUseCase MakeSetSkillPoints();

    // --- Use cases certifications ---
    AddCertificationUseCase MakeAddCertification();
    RemoveCertificationUseCase MakeRemoveCertification();

    // --- Use cases inventaire ---
    AddInventoryItemUseCase MakeAddInventoryItem();
    RemoveInventoryItemUseCase MakeRemoveInventoryItem();
    SetItemSlotUseCase MakeSetItemSlot();
    ReorderInventoryUseCase MakeReorderInventory();
    SetItemIconUseCase MakeSetItemIcon();


    AuthState MakeAuthState();
    ILoginUseCase MakeLogin();
    ILogoutUseCase MakeLogout();
    IGetTokenUseCase MakeGetToken();
}
