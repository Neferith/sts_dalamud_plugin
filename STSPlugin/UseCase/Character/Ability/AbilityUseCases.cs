using System;
using System.Linq;
using System.Threading.Tasks;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.CharacterUseCases;

/// <summary>Résultat de la tentative d'équipement d'une compétence.</summary>
public enum EquipAbilityResult
{
    Success,
    AbilityNotFound,
    NotEnoughPoints,
    RankTooLow,
    AlreadyMaxLevel,
    PreviousLevelRequired,
    LevelCapReached,
}

/// <summary>
/// Cas d'usage : apprendre ou monter de niveau une compétence.
/// Les points gratuits sont lus depuis les certifications du personnage.
/// </summary>
public interface EquipAbilityUseCase
{
    Task<EquipAbilityResult> ExecuteAsync(Character character, string abilityId, int targetLevel);
}

/// <summary>Implémentation par défaut de <see cref="EquipAbilityUseCase"/>.</summary>
public class DefaultEquipAbilityUseCase : EquipAbilityUseCase
{
    private readonly ICharacterRepository _characterRepository;
    private readonly AbilityRepository    _abilityRepository;

    public DefaultEquipAbilityUseCase(
        ICharacterRepository characterRepository,
        AbilityRepository abilityRepository)
    {
        _characterRepository = characterRepository;
        _abilityRepository   = abilityRepository;
    }

    public async Task<EquipAbilityResult> ExecuteAsync(Character character, string abilityId, int targetLevel)
    {
        var ability = _abilityRepository.GetById(abilityId);
        var result = EquipAbilityRules.Check(character, ability, targetLevel);
        if (result != EquipAbilityResult.Success)
            return result;

        var equipped = character.EquippedAbilities.FirstOrDefault(a => a.AbilityId == abilityId);
        if (equipped is null)
            character.EquippedAbilities.Add(new EquippedAbility { AbilityId = abilityId, Level = targetLevel });
        else
            equipped.Level = targetLevel;

        await _characterRepository.SaveAsync(character);
        return EquipAbilityResult.Success;
    }
}

/// <summary>Cas d'usage : retirer une compétence apprise.</summary>
public interface UnequipAbilityUseCase
{
    Task ExecuteAsync(Character character, string abilityId);
}

/// <summary>Implémentation par défaut de <see cref="UnequipAbilityUseCase"/>.</summary>
public class DefaultUnequipAbilityUseCase : UnequipAbilityUseCase
{
    private readonly ICharacterRepository _characterRepository;

    public DefaultUnequipAbilityUseCase(ICharacterRepository characterRepository)
        => _characterRepository = characterRepository;

    public async Task ExecuteAsync(Character character, string abilityId)
    {
        var removed = character.EquippedAbilities.RemoveAll(a => a.AbilityId == abilityId) > 0;
        if (removed) await _characterRepository.SaveAsync(character);
    }
}

/// <summary>Cas d'usage : définir les points de compétence accordés par le MJ.</summary>
public interface SetSkillPointsUseCase
{
    Task ExecuteAsync(Character character, int points);
}

/// <summary>Implémentation par défaut de <see cref="SetSkillPointsUseCase"/>.</summary>
public class DefaultSetSkillPointsUseCase : SetSkillPointsUseCase
{
    private readonly ICharacterRepository _characterRepository;

    public DefaultSetSkillPointsUseCase(ICharacterRepository characterRepository)
        => _characterRepository = characterRepository;

    public async Task ExecuteAsync(Character character, int points)
    {
        character.SkillPoints = Math.Max(0, points);
        await _characterRepository.SaveAsync(character);
    }
}
