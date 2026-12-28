using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain;

/// <summary>
/// Applique les postures : un trait qui se déclare n'agit que si le joueur l'a activé.
/// Le reste du calcul n'a rien à savoir des postures.
/// </summary>
public static class Stances
{
    /// <summary>Ne garde que les effets qui valent en ce moment.</summary>
    /// <param name="traits">Traits du personnage.</param>
    /// <param name="activeIds">Identifiants des traits activés.</param>
    /// <returns>Les mêmes traits, dans le même ordre.</returns>
    public static IReadOnlyList<Trait> Apply(IReadOnlyList<Trait> traits, IReadOnlyCollection<string> activeIds)
        => traits.Select(trait => trait.Activation is null ? trait : trait with
        {
            Effects = (trait.Effects ?? []).Where(effect => effect.WhenInactive != activeIds.Contains(trait.Id)).ToList(),
        }).ToList();
}
