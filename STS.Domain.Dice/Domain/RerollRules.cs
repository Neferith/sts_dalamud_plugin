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

    /// <summary>Calcule la disponibilité et le nombre de rerolls restants.</summary>
    /// <param name="rank">Rang courant du personnage.</param>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="rerollsUsed">Nombre de rerolls déjà consommés.</param>
    /// <param name="checkReroll">Use case de vérification des rerolls.</param>
    /// <returns>La disponibilité et le nombre de rerolls restants.</returns>
    public static ICheckRerollUseCase.Result Remaining(
        Rank rank,
        IEnumerable<Trait> traits,
        int rerollsUsed,
        ICheckRerollUseCase checkReroll)
        => checkReroll.Execute(Total(rank, traits), rerollsUsed);
}
