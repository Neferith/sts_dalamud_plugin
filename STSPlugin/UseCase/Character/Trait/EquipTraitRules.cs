using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.CharacterUseCases;

/// <summary>Contrôles consultables de l'équipement d'un trait.</summary>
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
        if (trait is null)
            return EquipTraitResult.TraitNotFound;

        if (character.HasTrait(trait.Id))
            return EquipTraitResult.AlreadyEquipped;

        if (trait.NeedsCertification)
            return EquipTraitResult.CertificationRequired;

        if (character.FreeTraitSlots <= 0)
            return EquipTraitResult.NoSlotAvailable;

        if (trait.RequiredJobIds != null && trait.RequiredJobIds.Count > 0)
        {
            if (character.JobId == null || !trait.RequiredJobIds.Contains(character.JobId))
                return EquipTraitResult.JobMismatch;
        }

        if (trait.ExclusiveGroup != null)
        {
            var conflict = character.EquippedTraitIds
                .Select(id => traitRepository.GetById(id))
                .Any(t => t?.ExclusiveGroup == trait.ExclusiveGroup);

            if (conflict) return EquipTraitResult.ExclusivityConflict;
        }

        return EquipTraitResult.Success;
    }
}
