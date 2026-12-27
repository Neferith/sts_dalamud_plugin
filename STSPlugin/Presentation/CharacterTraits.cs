using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.Presentation;

/// <summary>Retrouve les traits d'une fiche dans les règles.</summary>
public static class CharacterTraits
{
    /// <summary>Donne les traits équipés, puis les passifs : trait d'origine choisi et traits certifiés.</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <returns>Les traits connus ; les identifiants disparus sont ignorés.</returns>
    public static IReadOnlyList<Trait> Resolve(Character character, TraitRepository traits)
        => character.EquippedTraitIds
            .Union(character.GetPassiveTraitIds())
            .Select(traits.GetById)
            .OfType<Trait>()
            .ToList();
}
