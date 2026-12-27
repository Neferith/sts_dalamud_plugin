using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using STSPlugin.CharacterUseCases;

namespace STSPlugin.Presentation;

/// <summary>Explique le refus d'un trait, avec les mêmes règles que les use cases.</summary>
public static class EquipReasons
{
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
            EquipTraitResult.JobMismatch => "Réservé à un autre job.",
            EquipTraitResult.ExclusivityConflict => $"Incompatible avec {FindConflict(character, trait, traits)}.",
            EquipTraitResult.AlreadyEquipped => "Déjà équipé.",
            EquipTraitResult.CertificationRequired => "S'obtient par certification.",
            _ => "Introuvable dans les règles chargées.",
        };

    private static string FindConflict(Character character, Trait? trait, TraitRepository traits)
        => character.EquippedTraitIds
            .Select(traits.GetById)
            .FirstOrDefault(equipped => equipped is not null && equipped.ExclusiveGroup == trait?.ExclusiveGroup)?.Name
            ?? "un trait équipé";
}
