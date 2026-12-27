using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain;

/// <summary>Type d'effet mécanique d'un trait sur les jets de dés.</summary>
public enum TraitEffectType
{
    /// <summary>Rerolls supplémentaires (permanent ou contextuel).</summary>
    BonusRerolls,
    /// <summary>Réduit le palier de réussite lors d'un reroll.</summary>
    BonusPalier,
    /// <summary>Impose un mode de jet (Avantage ou Désavantage).</summary>
    ForceRollMode,
    /// <summary>Ajoute des réussites si un 0 apparaît dans le jet.</summary>
    BonusSuccessOnZero,
    /// <summary>Ajoute des réussites sur un type de jet.</summary>
    BonusSuccess,
    /// <summary>Requiert des réussites supplémentaires sur un type de jet.</summary>
    MalusSuccess,
    /// <summary>
    /// Ajoute des réussites sur le résultat d'un reroll.
    /// S'applique après le lancer du reroll, pas avant.
    /// </summary>
    BonusSuccessOnReroll,
    /// <summary>Effet déclaratif — géré par le joueur ou le MJ.</summary>
    Manual,
}

/// <summary>Effet mécanique d'un trait.</summary>
/// <param name="Type">Ce que fait l'effet.</param>
/// <param name="Value">Valeur du bonus ou du malus.</param>
/// <param name="ForcedMode">Mode imposé, pour <see cref="TraitEffectType.ForceRollMode"/>.</param>
/// <param name="Context">Contexte visé, au format de la version 25.5. Ignoré si une condition est présente.</param>
/// <param name="When">Jets visés, ou null pour tous.</param>
/// <param name="Unless">Jets exclus parmi ceux que vise <paramref name="When"/>.</param>
/// <param name="WhenInactive">Vrai si l'effet vaut quand la posture du trait est coupée, et seulement là.</param>
public record TraitEffect(
    TraitEffectType Type,
    int Value = 0,
    RollMode? ForcedMode = null,
    string? Context = null,
    ActionCondition? When = null,
    ActionCondition? Unless = null,
    bool WhenInactive = false
)
{
    /// <summary>Indique si l'effet vaut pour tous les jets, jet libre compris.</summary>
    public bool IsPermanent => Context is null && When is null && Unless is null;

    /// <summary>Indique si l'effet touche un jet.</summary>
    /// <param name="action">Action lancée, ou null pour un jet libre.</param>
    /// <returns>Vrai si l'effet s'applique.</returns>
    public bool AppliesTo(RollAction? action)
    {
        if (When is null && Unless is null)
            return Context is null || action?.Contexts.Contains(Context) == true;

        var details = action?.ResolveDetails() ?? [];
        if (details.Count == 0) return When is null;
        return details.Any(roll => When?.Matches(roll) != false && Unless?.Matches(roll) != true);
    }
}

/// <summary>Catégorie d'un trait.</summary>
public enum TraitCategory
{
    Origine,
    Connaissance,
    RoleDps,
    RoleSoigneur,
    RoleTank,
    Job,
}

/// <summary>
/// Représente un trait du système STS.
/// Entité immuable chargée depuis la source de données.
/// </summary>
public record Trait(
    string Id,
    string Name,
    string Description,
    TraitCategory Category,

    /// <summary>
    /// Identifiants des jobs requis pour accéder à ce trait.
    /// Null ou liste vide = accessible sans job particulier.
    /// Plusieurs jobs = accessible à tous les jobs listés.
    /// </summary>
    IReadOnlyList<string>? RequiredJobIds = null,

    string? ExclusiveGroup = null,
    IReadOnlyList<TraitEffect>? Effects = null,
    UsageLimit UsageLimit = UsageLimit.None,

    /// <summary>Libellé de l'interrupteur d'un trait qui se déclare. Null pour un trait toujours actif.</summary>
    string? Stance = null
)
{
    /// <summary>Indique un trait qui s'obtient par certification et ne prend jamais d'emplacement.</summary>
    public bool NeedsCertification => Category is TraitCategory.Origine or TraitCategory.Connaissance;
}
