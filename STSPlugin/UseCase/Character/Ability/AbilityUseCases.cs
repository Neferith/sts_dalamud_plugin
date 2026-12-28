using System.Linq;
using System.Threading.Tasks;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.CharacterUseCases;

/// <summary>
/// Cas d'usage : apprendre ou monter de niveau une compétence.
/// Les règles sont celles de <see cref="CharacterSkills"/>.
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
    private readonly JobRepository        _jobRepository;

    public DefaultEquipAbilityUseCase(
        ICharacterRepository characterRepository,
        AbilityRepository abilityRepository,
        JobRepository jobRepository)
    {
        _characterRepository = characterRepository;
        _abilityRepository   = abilityRepository;
        _jobRepository       = jobRepository;
    }

    public async Task<EquipAbilityResult> ExecuteAsync(Character character, string abilityId, int targetLevel)
    {
        var ability = _abilityRepository.GetById(abilityId);
        var result = CharacterSkills.For(character, _jobRepository).Check(ability, targetLevel);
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
