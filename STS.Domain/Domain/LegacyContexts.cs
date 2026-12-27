using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Sts.Domain;

/// <summary>
/// Traduit les contextes texte utilisés jusqu'à la version 25.5, encore présents dans les actions
/// personnalisées des joueurs. Seul endroit du code qui cite des identifiants de types et de caractéristiques :
/// ce format est figé, un nouveau type n'a rien à ajouter ici.
/// </summary>
public static class LegacyContexts
{
    private static readonly IReadOnlyDictionary<string, ActionDetails> Known = new Dictionary<string, ActionDetails>
    {
        ["attaque"] = Roll("attaque"),
        ["attaque_melee"] = Roll("attaque", "distance", "contact"),
        ["attaque_distance"] = Roll("attaque", "distance", "a_distance"),
        ["attaque_magique"] = Roll("attaque", "degats", "magique"),
        ["attaque_surprise"] = Roll("attaque", "surprise", "oui"),
        ["attaque_non_melee"] = Roll("attaque", "distance", "a_distance"),
        ["attaque_non_distance"] = Roll("attaque", "distance", "contact"),
        ["attaque_non_magique"] = Roll("attaque", "degats", "physique"),
        ["defense"] = Roll("defense"),
        ["defense_physique"] = Roll("defense", "degats", "physique"),
        ["defense_magique"] = Roll("defense", "degats", "magique"),
        ["defense_non_melee"] = Roll("defense", "distance", "a_distance"),
        ["defense_non_distance"] = Roll("defense", "distance", "contact"),
        ["defense_non_magique"] = Roll("defense", "degats", "physique"),
        ["connaissance_vie"] = Roll("connaissance", "sujet", "vie"),
        ["connaissance_technologie"] = Roll("connaissance", "sujet", "technologie"),
        ["connaissance_monde"] = Roll("connaissance", "sujet", "monde"),
        ["connaissance_arcane"] = Roll("connaissance", "sujet", "arcane"),
        ["etherologie"] = Roll("connaissance", "sujet", "etherologie"),
        ["discretion"] = Roll("discretion"),
        ["intimidation"] = Roll("intimidation"),
        ["marchandage"] = Roll("marchandage"),
        ["alchimie"] = Roll("alchimie"),
        ["magitek"] = Roll("magitek"),
        ["deguisement"] = Roll("representation"),
    };

    /// <summary>Tous les contextes qui se traduisent.</summary>
    public static IReadOnlyCollection<string> Names { get; } = [.. Known.Keys];

    /// <summary>
    /// Traduit les contextes d'une action. Les contextes d'un même type décrivent un seul jet ;
    /// deux valeurs pour une même caractéristique donnent un jet par valeur.
    /// </summary>
    /// <param name="contexts">Contextes de l'action.</param>
    /// <returns>Un élément par jet possible. Vide si aucun contexte ne se traduit.</returns>
    public static IReadOnlyList<ActionDetails> Translate(IReadOnlyCollection<string> contexts)
        => contexts
            .Select(context => Known.GetValueOrDefault(context))
            .OfType<ActionDetails>()
            .GroupBy(details => details.TypeId)
            .SelectMany(Combine)
            .ToList();

    private static IEnumerable<ActionDetails> Combine(IGrouping<string, ActionDetails> sameType)
    {
        var none = ImmutableDictionary<string, string>.Empty;
        // Une attaque de la 25.5 est une surprise seulement si elle le dit.
        IEnumerable<ImmutableDictionary<string, string>> rolls =
            [sameType.Key == "attaque" ? none.Add("surprise", "non") : none];

        var choices = sameType.SelectMany(details => details.Values).Distinct().GroupBy(value => value.Key);
        foreach (var choice in choices)
            rolls = rolls.SelectMany(roll => choice.Select(value => roll.SetItem(value.Key, value.Value)));

        return rolls.Select(values => new ActionDetails(sameType.Key, values));
    }

    private static ActionDetails Roll(string typeId)
        => new(typeId, ImmutableDictionary<string, string>.Empty);

    private static ActionDetails Roll(string typeId, string characteristicId, string valueId)
        => new(typeId, ImmutableDictionary<string, string>.Empty.Add(characteristicId, valueId));
}
