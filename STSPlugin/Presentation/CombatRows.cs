using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.Presentation;

/// <summary>Posture proposée au joueur.</summary>
/// <param name="TraitId">Identifiant du trait.</param>
/// <param name="Label">Libellé de l'interrupteur.</param>
/// <param name="Description">Description du trait, précédée de son nom si le libellé en donne un autre.</param>
/// <param name="IsActive">Vrai si la posture est activée.</param>
/// <param name="State">Ce qu'elle donne en ce moment, ou vide.</param>
/// <param name="Tone">Couleur de cet état.</param>
public sealed record StanceRow(
    string TraitId, string Label, string Description, bool IsActive, string State, TextTone Tone)
{
    /// <summary>Prépare les postures d'un personnage.</summary>
    /// <param name="traits">Ses traits, avec tous leurs effets.</param>
    /// <param name="activeIds">Identifiants des traits activés.</param>
    /// <returns>Une ligne par trait qui se déclare.</returns>
    public static IReadOnlyList<StanceRow> Create(IReadOnlyList<Trait> traits, IReadOnlyCollection<string> activeIds)
        => traits
            .Where(trait => trait.Activation is not null)
            .Select(trait => Create(trait, activeIds.Contains(trait.Id)))
            .ToList();

    private static StanceRow Create(Trait trait, bool isActive)
    {
        var description = trait.Description.Trim();
        var label = trait.Activation!.Label;
        var (state, tone) = DescribeState(trait, isActive);
        return new StanceRow(
            trait.Id,
            label,
            label == trait.Name ? description : $"{trait.Name} : {description}",
            isActive,
            state,
            tone);
    }

    private static (string State, TextTone Tone) DescribeState(Trait trait, bool isActive)
    {
        // Une posture qui agit aussi au repos dit ce qu'elle donne, si c'est le même nombre pour tous ses jets.
        if (trait.Effects?.Any(effect => effect.WhenInactive) == true
            && trait.Effects.Where(effect => effect.WhenInactive != isActive).Select(Successes).Distinct().ToList()
                is [{ } successes])
            return ($"{RollDisplay.Signed(successes)} {(Math.Abs(successes) > 1 ? "réussites" : "réussite")}",
                successes > 0 ? TextTone.Success : TextTone.Warning);

        return isActive ? ("Active", TextTone.Success) : (string.Empty, TextTone.Muted);
    }

    private static int? Successes(TraitEffect effect) => effect.Type switch
    {
        TraitEffectType.Successes => effect.Value,
        _ => null,
    };
}

/// <summary>Trait ou compétence dont les utilisations se comptent.</summary>
/// <param name="Id">Identifiant.</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Limit">Limite, au niveau atteint pour une compétence.</param>
/// <param name="IsStance">Vrai pour une posture : l'activer compte une utilisation.</param>
public sealed record LimitedUse(string Id, string Name, UsageLimit Limit, bool IsStance = false)
{
    /// <summary>Retrouve ce qui se compte pour un trait.</summary>
    /// <param name="trait">Trait du personnage.</param>
    /// <returns>Null si son usage est libre.</returns>
    public static LimitedUse? Of(Trait trait)
        => trait.UsageLimit is { } limit ? new LimitedUse(trait.Id, trait.Name.Trim(), limit, trait.Activation is not null) : null;

    /// <summary>Retrouve ce qui se compte pour un personnage.</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="traits">Ses traits.</param>
    /// <param name="abilities">Compétences des règles.</param>
    /// <returns>Les limites par combat, puis celles par event.</returns>
    public static IReadOnlyList<LimitedUse> Of(
        Character character, IReadOnlyList<Trait> traits, AbilityRepository abilities)
        => traits
            .Select(Of)
            .Concat(character.EquippedAbilities
                .Select(equipped => (Ability: abilities.GetById(equipped.AbilityId), equipped.Level))
                .Select(known => known.Ability?.LimitAt(known.Level) is { } limit
                    ? new LimitedUse(known.Ability.Id, known.Ability.Name.Trim(), limit)
                    : null))
            .OfType<LimitedUse>()
            .OrderBy(item => item.Limit.Period)
            .ToList();
}
