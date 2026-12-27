using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace Sts.Domain.Dice;

/// <summary>Rerolls qu'un trait donne sur certains jets seulement.</summary>
/// <param name="TraitName">Nom du trait.</param>
/// <param name="Left">Rerolls restants pour cet event.</param>
public sealed record ActionReroll(string TraitName, int Left);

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
            .Where(e => e.Type == TraitEffectType.BonusRerolls && e.IsPermanent)
            .Sum(e => e.Value);

    /// <summary>Donne les rerolls qui ne valent que pour une action, avec de quoi les compter.</summary>
    /// <param name="traits">Traits équipés du personnage.</param>
    /// <param name="action">Action lancée, ou null pour un jet libre.</param>
    /// <returns>Une clé stable, le nom du trait et les rerolls par event, pour chaque effet concerné.</returns>
    public static IEnumerable<(string Key, string TraitName, int Total)> ForAction(
        IEnumerable<Trait> traits, RollAction? action)
        => from trait in traits
           from indexed in (trait.Effects ?? []).Select((effect, index) => (effect, index))
           where indexed.effect.Type == TraitEffectType.BonusRerolls
               && !indexed.effect.IsPermanent
               && indexed.effect.AppliesTo(action)
           select ($"{trait.Id}#{indexed.index}", trait.Name, indexed.effect.Value);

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
