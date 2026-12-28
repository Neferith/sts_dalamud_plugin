using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain;

/// <summary>Ce qu'un effet de trait change. Le moment où il joue est un <see cref="EffectTrigger"/>.</summary>
public enum TraitEffectType
{
    /// <summary>Réussites en plus, ou en moins si la valeur est négative.</summary>
    Successes,
    /// <summary>Palier de réussite. Une valeur négative rend le jet plus facile.</summary>
    Threshold,
    /// <summary>Mode de jet imposé (avantage ou désavantage).</summary>
    RollMode,
    /// <summary>Rerolls en plus, pour l'event ou pour certaines actions.</summary>
    Rerolls,
    /// <summary>Ajoute les réussites en plus d'un autre type d'action. Ni l'avantage, ni le palier.</summary>
    BonusesOf,
    /// <summary>Propose un dé dont le résultat remplace le nombre de réussites. La valeur est le nombre de faces.</summary>
    ReplacementDie,
    /// <summary>Permet d'offrir un de ses rerolls à un allié.</summary>
    OfferReroll,
    /// <summary>Aucun effet sur les dés : géré par le joueur ou le MJ.</summary>
    Manual,
}

/// <summary>Moment où joue un effet de trait.</summary>
public enum EffectTrigger
{
    /// <summary>À chaque jet, reroll compris.</summary>
    Always,
    /// <summary>Seulement au reroll.</summary>
    OnReroll,
    /// <summary>Seulement si un 0 sort.</summary>
    OnZero,
    /// <summary>Après un jet sans aucune réussite.</summary>
    OnFailure,
}

/// <summary>Effet mécanique d'un trait.</summary>
/// <param name="Type">Ce que fait l'effet.</param>
/// <param name="Value">Valeur, négative pour un malus de réussites ou un palier plus facile.</param>
/// <param name="ForcedMode">Mode imposé, pour <see cref="TraitEffectType.RollMode"/>.</param>
/// <param name="Context">Contexte visé, au format de la version 25.5. Ignoré si une condition est présente.</param>
/// <param name="When">Jets visés, ou null pour tous.</param>
/// <param name="Unless">Jets exclus parmi ceux que vise <paramref name="When"/>.</param>
/// <param name="WhenInactive">Vrai si l'effet vaut quand la posture du trait est coupée, et seulement là.</param>
/// <param name="Trigger">Moment où l'effet joue.</param>
/// <param name="From">Type d'action dont viennent les réussites, pour <see cref="TraitEffectType.BonusesOf"/>.</param>
public record TraitEffect(
    TraitEffectType Type,
    int Value = 0,
    RollMode? ForcedMode = null,
    string? Context = null,
    ActionCondition? When = null,
    ActionCondition? Unless = null,
    bool WhenInactive = false,
    EffectTrigger Trigger = EffectTrigger.Always,
    string? From = null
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

/// <summary>Façon dont un trait entre en jeu.</summary>
public enum ActivationMode
{
    /// <summary>Le joueur l'active et la coupe quand il veut.</summary>
    Stance,
    /// <summary>Le joueur l'arme pour un seul jet, celui que le trait concerne, et ses rerolls.</summary>
    NextRoll,
}

/// <summary>Déclaration d'un trait qui n'agit que si le joueur l'active.</summary>
/// <param name="Mode">Façon dont il entre en jeu.</param>
/// <param name="Label">Libellé de l'interrupteur.</param>
public sealed record TraitActivation(ActivationMode Mode, string Label);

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
    /// <summary>Catégorie, ou null si cette version du plugin ne la connaît pas : le trait n'est alors proposé nulle part.</summary>
    TraitCategory? Category,

    /// <summary>
    /// Identifiants des jobs requis pour accéder à ce trait.
    /// Null ou liste vide = accessible sans job particulier.
    /// Plusieurs jobs = accessible à tous les jobs listés.
    /// </summary>
    IReadOnlyList<string>? RequiredJobIds = null,

    string? ExclusiveGroup = null,
    IReadOnlyList<TraitEffect>? Effects = null,

    /// <summary>Limite d'usage, ou null si l'usage est libre.</summary>
    UsageLimit? UsageLimit = null,

    /// <summary>Déclaration demandée au joueur, ou null pour un trait toujours actif.</summary>
    TraitActivation? Activation = null
)
{
    /// <summary>Indique un trait qui s'obtient par certification et ne prend jamais d'emplacement.</summary>
    public bool NeedsCertification => Category is TraitCategory.Origine or TraitCategory.Connaissance;

    /// <summary>Indique un trait réservé à d'autres jobs.</summary>
    /// <param name="jobId">Job du personnage, ou null.</param>
    /// <returns>Vrai si le job n'est pas autorisé.</returns>
    public bool IsReservedToOthers(string? jobId)
        => RequiredJobIds is { Count: > 0 } && (jobId is null || !RequiredJobIds.Contains(jobId));
}
