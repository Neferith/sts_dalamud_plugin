using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using STSPlugin.CharacterUseCases;

namespace STSPlugin.Presentation;

/// <summary>Explique un refus d'équipement, avec les mêmes règles que les use cases.</summary>
public static class EquipReasons
{
    private const string OtherJob = "Réservé à un autre job.";
    private const string Unknown = "Introuvable dans les règles chargées.";

    /// <summary>Explique le refus d'un trait.</summary>
    /// <param name="result">Résultat du contrôle.</param>
    /// <param name="character">Personnage.</param>
    /// <param name="trait">Trait demandé, ou null s'il est inconnu.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <returns>La raison, ou null si le trait peut être équipé.</returns>
    public static string? Describe(
        EquipTraitResult result, Character character, Trait? trait, TraitRepository traits)
        => result switch
        {
            EquipTraitResult.Success => null,
            EquipTraitResult.NoSlotAvailable => "Tous les emplacements sont pris.",
            EquipTraitResult.JobMismatch => OtherJob,
            EquipTraitResult.ExclusivityConflict => $"Incompatible avec {FindConflict(character, trait, traits)}.",
            EquipTraitResult.AlreadyEquipped => "Déjà équipé.",
            EquipTraitResult.CertificationRequired => "S'obtient par certification.",
            _ => Unknown,
        };

    /// <summary>Explique le refus d'un niveau de compétence.</summary>
    /// <param name="result">Résultat du contrôle.</param>
    /// <param name="character">Personnage.</param>
    /// <param name="ability">Compétence demandée, ou null si elle est inconnue.</param>
    /// <param name="targetLevel">Niveau demandé.</param>
    /// <returns>La raison, ou null si le niveau peut être appris.</returns>
    public static string? Describe(
        EquipAbilityResult result, Character character, Ability? ability, int targetLevel)
        => result switch
        {
            EquipAbilityResult.Success => null,
            EquipAbilityResult.NotEnoughPoints => $"Il manque {MissingPoints(character, ability, targetLevel)}.",
            EquipAbilityResult.RankTooLow => "Rang insuffisant.",
            EquipAbilityResult.PreviousLevelRequired => $"Il faut d'abord le niveau {targetLevel - 1}.",
            EquipAbilityResult.LevelCapReached => "Limite de compétences de ce niveau atteinte pour votre rang.",
            EquipAbilityResult.AlreadyMaxLevel => "Niveau maximal atteint.",
            // La règle répond « introuvable » aussi pour une compétence d'un autre job.
            _ when ability is not null && JobCompatibility.IsAbilityReservedToOthers(ability, character.JobId) => OtherJob,
            _ => Unknown,
        };

    private static string FindConflict(Character character, Trait? trait, TraitRepository traits)
        => character.EquippedTraitIds
            .Select(traits.GetById)
            .FirstOrDefault(equipped => equipped is not null && equipped.ExclusiveGroup == trait?.ExclusiveGroup)?.Name
            ?? "un trait équipé";

    private static string MissingPoints(Character character, Ability? ability, int targetLevel)
    {
        if (ability is null)
            return "des points";

        // RemainingSkillPoints s'arrête à 0 et cacherait un dépassement.
        var remaining = character.SkillPoints - character.SpentSkillPoints;
        return SheetTexts.Points(EquipAbilityRules.Cost(character, ability, targetLevel) - remaining);
    }
}
