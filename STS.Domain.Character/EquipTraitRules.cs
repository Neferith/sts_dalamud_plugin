using System.Linq;
using Sts.Domain.Repository;

namespace Sts.Domain.Character;

/// <summary>Résultat de la tentative d'équipement d'un trait.</summary>
public enum EquipTraitResult
{
    /// <summary>Le trait a été équipé avec succès.</summary>
    Success,
    /// <summary>Le trait est introuvable dans le repository.</summary>
    TraitNotFound,
    /// <summary>Le trait est déjà équipé.</summary>
    AlreadyEquipped,
    /// <summary>Plus de slots de traits disponibles.</summary>
    NoSlotAvailable,
    /// <summary>Le job requis pour ce trait n'est pas celui du personnage.</summary>
    JobMismatch,
    /// <summary>Un trait du même groupe d'exclusivité est déjà équipé.</summary>
    ExclusivityConflict,
    /// <summary>Le trait s'obtient par certification.</summary>
    CertificationRequired,
}

/// <summary>Contrôles de l'équipement d'un trait. Le plugin et le site appliquent les mêmes.</summary>
public static class EquipTraitRules
{
    /// <summary>Vérifie les règles d'équipement sans modifier le personnage.</summary>
    /// <param name="character">Personnage candidat.</param>
    /// <param name="trait">Trait trouvé dans les règles, ou null s'il est absent.</param>
    /// <param name="traitRepository">Repository utilisé pour résoudre les traits équipés.</param>
    /// <returns>Le premier résultat de refus rencontré, ou Success.</returns>
    public static EquipTraitResult Check(
        Character character, Trait? trait, TraitRepository traitRepository)
    {
        if (trait?.Category is null)
            return EquipTraitResult.TraitNotFound;

        if (character.HasTrait(trait.Id))
            return EquipTraitResult.AlreadyEquipped;

        if (trait.NeedsCertification)
            return EquipTraitResult.CertificationRequired;

        if (character.FreeTraitSlots <= 0)
            return EquipTraitResult.NoSlotAvailable;

        if (trait.IsReservedToOthers(character.JobId))
            return EquipTraitResult.JobMismatch;

        return FindConflict(character, trait, traitRepository) is null
            ? EquipTraitResult.Success
            : EquipTraitResult.ExclusivityConflict;
    }

    /// <summary>Explique pourquoi un trait ne peut pas être équipé.</summary>
    /// <param name="character">Personnage candidat.</param>
    /// <param name="trait">Trait trouvé dans les règles, ou null s'il est absent.</param>
    /// <param name="traitRepository">Traits des règles.</param>
    /// <returns>La raison, ou null si le trait peut être équipé.</returns>
    public static string? FindProblem(Character character, Trait? trait, TraitRepository traitRepository)
        => Describe(Check(character, trait, traitRepository), character, trait, traitRepository);

    /// <summary>Explique un refus.</summary>
    /// <param name="result">Résultat du contrôle.</param>
    /// <param name="character">Personnage candidat.</param>
    /// <param name="trait">Trait demandé, ou null s'il est inconnu.</param>
    /// <param name="traitRepository">Traits des règles.</param>
    /// <returns>La raison, ou null si le trait peut être équipé.</returns>
    public static string? Describe(
        EquipTraitResult result, Character character, Trait? trait, TraitRepository traitRepository)
        => result switch
        {
            EquipTraitResult.Success => null,
            EquipTraitResult.NoSlotAvailable => "Tous les emplacements sont pris.",
            EquipTraitResult.JobMismatch => "Réservé à un autre job.",
            EquipTraitResult.ExclusivityConflict
                => $"Incompatible avec {FindConflict(character, trait, traitRepository)?.Name ?? "un trait équipé"}.",
            EquipTraitResult.AlreadyEquipped => "Déjà équipé.",
            EquipTraitResult.CertificationRequired => "S'obtient par certification.",
            _ => "Introuvable dans les règles chargées.",
        };

    private static Trait? FindConflict(Character character, Trait? trait, TraitRepository traitRepository)
        => trait?.ExclusiveGroup is not { } group
            ? null
            : character.EquippedTraitIds
                .Select(traitRepository.GetById)
                .FirstOrDefault(equipped => equipped?.ExclusiveGroup == group);
}
