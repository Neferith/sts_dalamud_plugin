using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace Sts.Domain.Dice;

/// <summary>Calcule les rerolls disponibles à partir du rang et des traits équipés.</summary>
public static class RerollRules
{
    /// <summary>Calcule le total des rerolls du rang et des bonus permanents des traits.</summary>
    /// <param name="rank">Rang courant du personnage.</param>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <returns>Nombre total de rerolls disponibles.</returns>
    public static int Total(Rank rank, IEnumerable<Trait> traits)
        => rank.Rerolls + traits
            .Where(t => t.Effects != null)
            .SelectMany(t => t.Effects!)
            .Where(e => e.Type == TraitEffectType.BonusRerolls && e.Context == null)
            .Sum(e => e.Value);
}
