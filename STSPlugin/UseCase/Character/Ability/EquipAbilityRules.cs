using System;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;

namespace STSPlugin.CharacterUseCases;

/// <summary>Contrôles consultables de l'équipement d'une compétence.</summary>
public static class EquipAbilityRules
{
    /// <summary>Vérifie les règles d'équipement sans modifier le personnage.</summary>
    /// <param name="character">Personnage candidat.</param>
    /// <param name="ability">Compétence trouvée dans les règles, ou null si elle est absente.</param>
    /// <param name="targetLevel">Niveau demandé.</param>
    /// <returns>Le premier résultat de refus rencontré, ou Success.</returns>
    public static EquipAbilityResult Check(
        Character character, Ability? ability, int targetLevel)
    {
        if (ability is null) return EquipAbilityResult.AbilityNotFound;

        if (ability.Category != AbilityCategory.Weapon &&
            ability.RequiredJobIds != null && ability.RequiredJobIds.Count > 0)
        {
            if (character.JobId == null || !ability.RequiredJobIds.Contains(character.JobId))
                return EquipAbilityResult.AbilityNotFound;
        }

        var rank         = Rank.Get(character.RankKey);
        var currentLevel = character.GetAbilityLevel(ability.Id);
        var freePoints   = character.GetFreePointsForAbility(ability.Id);

        if (currentLevel >= ability.MaxLevel)
            return EquipAbilityResult.AlreadyMaxLevel;

        if (targetLevel > ability.StartLevel && currentLevel < targetLevel - 1)
            return EquipAbilityResult.PreviousLevelRequired;

        var paidLevel = Math.Max(0, targetLevel - freePoints);

        if (paidLevel > 0 && !rank.AllowsAbilityLevel(targetLevel))
            return EquipAbilityResult.RankTooLow;

        if (targetLevel == 2 && rank.MaxAbilityLv2 != -1)
        {
            if (character.CountAbilitiesAtLevel(2) >= rank.MaxAbilityLv2)
                return EquipAbilityResult.LevelCapReached;
        }
        if (targetLevel == 3 && rank.MaxAbilityLv3 != -1)
        {
            if (character.CountAbilitiesAtLevel(3) >= rank.MaxAbilityLv3)
                return EquipAbilityResult.LevelCapReached;
        }

        if (Cost(character, ability, targetLevel) > character.RemainingSkillPoints)
            return EquipAbilityResult.NotEnoughPoints;

        return EquipAbilityResult.Success;
    }

    /// <summary>Calcule les points à dépenser pour atteindre un niveau, points offerts déduits.</summary>
    /// <param name="character">Personnage candidat.</param>
    /// <param name="ability">Compétence.</param>
    /// <param name="targetLevel">Niveau demandé.</param>
    /// <returns>Le coût depuis le niveau actuel.</returns>
    public static int Cost(Character character, Ability ability, int targetLevel)
    {
        var freePoints = character.GetFreePointsForAbility(ability.Id);
        var currentPaid = Math.Max(0, character.GetAbilityLevel(ability.Id) - freePoints);
        var targetPaid = Math.Max(0, targetLevel - freePoints);
        return targetPaid - currentPaid;
    }
}
