using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain.DataSource;
using STS.Domain;

namespace Sts.Domain.Character;

/// <summary>Effet d'un objet, prêt à afficher.</summary>
/// <param name="Text">Ce qu'il donne et sur quels jets (ex : « +1 réussite : Défense · Aérienne »).</param>
/// <param name="IsActive">Vrai s'il s'applique en ce moment.</param>
public sealed record ItemEffectText(string Text, bool IsActive);

/// <summary>
/// Effets des objets sur les jets. Un objet qui agit devient un trait : la suite du calcul ne fait pas la différence.
/// </summary>
public static class ItemEffects
{
    private const string UnreadableText = "Effet inconnu de cette version, non appliqué";

    /// <summary>Donne les objets qui agissent, sous forme de traits à leur nom.</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <param name="logger">Reçoit les effets illisibles, qui sont ignorés.</param>
    /// <returns>Un trait par objet qui agit.</returns>
    public static IReadOnlyList<Trait> GetItemTraits(
        this Character character, ActionCatalog catalog, IStsLogger? logger = null)
        => character.Inventory
            .Where(item => item.Effects is { Count: > 0 } && IsActive(character, item))
            .Select(item => new Trait(
                Id: "objet:" + item.Id,
                Name: item.Name,
                Description: item.Description,
                Category: null,
                Effects: item.Effects!.Select(effect => ReadOrWarn(item, effect, catalog, logger)).OfType<TraitEffect>().ToList()))
            .Where(trait => trait.Effects!.Count > 0)
            .ToList();

    /// <summary>Décrit l'effet d'un objet de la fiche.</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="item">Objet de cette fiche.</param>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>L'effet, ou null si l'objet n'en a pas.</returns>
    public static ItemEffectText? DescribeEffect(this Character character, CharacterItem item, ActionCatalog catalog)
    {
        if (item.Effects is not { Count: > 0 } effects || item.IsCounted) return null;

        var text = string.Join(", ", effects.Select(effect => Describe(effect, catalog)));
        if (effects.All(effect => Read(effect, catalog, out _) is null)) return new ItemEffectText(text, false);
        return IsActive(character, item)
            ? new ItemEffectText(text, true)
            : new ItemEffectText(text + " (une fois en main)", false);
    }

    /// <summary>Décrit un effet.</summary>
    /// <param name="effect">Effet d'un objet.</param>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Ce qu'il donne et sur quels jets.</returns>
    public static string Describe(TraitEffectData effect, ActionCatalog catalog)
        => Read(effect, catalog, out _) is { } known
            ? $"{Gives(known)} : {catalog.Describe(known.When)}"
            : UnreadableText;

    /// <summary>Un objet compté n'agit pas tout seul, et une arme seulement si elle est en main.</summary>
    private static bool IsActive(Character character, CharacterItem item)
        => !item.IsCounted
        && (item.Category != ItemCategory.Weapon
            || character.MainHandItemId == item.Id
            || character.OffHandItemId == item.Id);

    private static TraitEffect? ReadOrWarn(
        CharacterItem item, TraitEffectData data, ActionCatalog catalog, IStsLogger? logger)
    {
        var effect = Read(data, catalog, out var problem);
        if (problem is not null)
            logger?.Warning("[STS] Effet ignoré sur l'objet {0} : {1}.", item.Id, problem);

        return effect;
    }

    /// <summary>Refuse aussi ce qu'un objet ne sait pas porter : la fiche l'afficherait mal.</summary>
    private static TraitEffect? Read(TraitEffectData data, ActionCatalog catalog, out string? problem)
    {
        if (TraitEffectRules.Read(data, catalog, out problem) is not { } effect) return null;

        var isSupported = effect is { Trigger: EffectTrigger.Always, Unless: null, Context: null, WhenInactive: false }
            && effect.ForcedMode != RollMode.Normal
            && effect.Type is TraitEffectType.Successes or TraitEffectType.RollMode or TraitEffectType.Rerolls;
        if (isSupported) return effect;

        problem = $"« {data.Type} » impossible pour un objet";
        return null;
    }

    private static string Gives(TraitEffect effect) => effect.Type switch
    {
        TraitEffectType.Successes => FormattableString.Invariant(
            $"{effect.Value:+0;-0;0} réussite{(Math.Abs(effect.Value) > 1 ? "s" : string.Empty)}"),
        TraitEffectType.Rerolls => FormattableString.Invariant(
            $"{effect.Value} reroll{(effect.Value > 1 ? "s" : string.Empty)} par event"),
        _ => effect.ForcedMode == RollMode.Avantage ? "Avantage" : "Désavantage",
    };
}
