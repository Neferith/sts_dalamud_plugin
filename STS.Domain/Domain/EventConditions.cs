using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain;

/// <summary>
/// Applique aux traits ce qui est choisi au début de l'event (ex : le milieu). Le résultat ne contient plus
/// que des conditions sur les jets : la suite du calcul n'a rien à savoir de l'event.
/// </summary>
public static class EventConditions
{
    /// <summary>Retire les effets qui ne valent pas pour cet event, et la part déjà remplie des autres conditions.</summary>
    /// <param name="traits">Traits du personnage.</param>
    /// <param name="catalog">Caractéristiques des règles.</param>
    /// <param name="chosen">Identifiant de la valeur choisie, par identifiant de caractéristique. Absente si rien n'est choisi.</param>
    /// <returns>Les mêmes traits, dans le même ordre.</returns>
    public static IReadOnlyList<Trait> Apply(
        IReadOnlyList<Trait> traits, ActionCatalog catalog, IReadOnlyDictionary<string, string> chosen)
    {
        var eventIds = catalog.EventCharacteristics.Select(characteristic => characteristic.Id).ToHashSet();
        return traits.Select(trait => DependsOnEvent(trait, eventIds)
            ? trait with { Effects = trait.Effects!.Select(effect => Resolve(effect, eventIds, chosen)).OfType<TraitEffect>().ToList() }
            : trait).ToList();
    }

    private static bool DependsOnEvent(Trait trait, HashSet<string> eventIds)
        => trait.Effects?.Any(effect => Mentions(effect.When, eventIds) || Mentions(effect.Unless, eventIds)) == true;

    private static bool Mentions(ActionCondition? condition, HashSet<string> eventIds)
        => condition?.Values.Keys.Any(eventIds.Contains) == true;

    /// <summary>Rend l'effet valable pour cet event, ou null s'il n'y sert pas.</summary>
    private static TraitEffect? Resolve(
        TraitEffect effect, HashSet<string> eventIds, IReadOnlyDictionary<string, string> chosen)
    {
        if (effect.When is { } when && Mentions(when, eventIds))
        {
            if (!IsMet(when, eventIds, chosen)) return null;
            effect = effect with { When = Remaining(when, eventIds) };
        }

        if (effect.Unless is { } unless && Mentions(unless, eventIds))
        {
            var remaining = Remaining(unless, eventIds);
            if (!IsMet(unless, eventIds, chosen)) return effect with { Unless = null };
            if (remaining is null) return null;
            effect = effect with { Unless = remaining };
        }

        return effect;
    }

    private static bool IsMet(
        ActionCondition condition, HashSet<string> eventIds, IReadOnlyDictionary<string, string> chosen)
        => condition.Values
            .Where(asked => eventIds.Contains(asked.Key))
            .All(asked => chosen.TryGetValue(asked.Key, out var value) && value == asked.Value);

    /// <summary>Ce que la condition demande encore au jet, ou null si elle ne parlait que de l'event.</summary>
    private static ActionCondition? Remaining(ActionCondition condition, HashSet<string> eventIds)
    {
        var values = condition.Values
            .Where(asked => !eventIds.Contains(asked.Key))
            .ToDictionary(asked => asked.Key, asked => asked.Value);
        return condition.TypeId is null && values.Count == 0 ? null : new ActionCondition(condition.TypeId, values);
    }
}
