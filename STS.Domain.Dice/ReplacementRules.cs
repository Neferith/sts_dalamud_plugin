using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace Sts.Domain.Dice;

/// <summary>Trouve les dés qui peuvent remplacer un jet raté.</summary>
public static class ReplacementRules
{
    /// <summary>Indique un jet que l'on peut encore remplacer.</summary>
    /// <param name="result">Dernier résultat, ou null.</param>
    /// <returns>Vrai pour un jet sans aucune réussite, pas déjà remplacé.</returns>
    public static bool IsReplaceable(RollResult? result) => result is { Successes: 0, Replacement: null };

    /// <summary>Donne les traits qui proposent un dé pour ce jet.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="result">Dernier résultat, ou null.</param>
    /// <returns>Le trait et le nombre de faces. Vide si le jet n'est pas raté.</returns>
    public static IReadOnlyList<(Trait Trait, int Faces)> Find(IReadOnlyList<Trait> traits, RollResult? result)
        => !IsReplaceable(result)
            ? []
            : traits
                .SelectMany(trait => (trait.Effects ?? []).Select(effect => (Trait: trait, Effect: effect)))
                .Where(item => item.Effect.Type == TraitEffectType.ReplacementDie && item.Effect.AppliesTo(result!.Action))
                .Select(item => (item.Trait, item.Effect.Value))
                .ToList();
}
