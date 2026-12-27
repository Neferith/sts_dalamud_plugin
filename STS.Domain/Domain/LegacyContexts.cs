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
    private const string AttackType = "type_attaque";
    private const string Melee = "melee";
    private const string Ranged = "a_distance";
    private const string Magic = "magique";

    private static readonly IReadOnlyDictionary<string, Meaning> Known = new Dictionary<string, Meaning>
    {
        ["attaque"] = new("attaque"),
        ["attaque_melee"] = new("attaque", AttackType, Melee),
        ["attaque_distance"] = new("attaque", AttackType, Ranged),
        ["attaque_magique"] = new("attaque", AttackType, Magic),
        ["attaque_surprise"] = new("attaque", "surprise", "oui"),
        ["attaque_non_melee"] = new("attaque", AttackType, Ranged, Magic),
        ["attaque_non_distance"] = new("attaque", AttackType, Melee, Magic),
        ["attaque_non_magique"] = new("attaque", AttackType, Melee, Ranged),
        ["defense"] = new("defense"),
        ["defense_physique"] = new("defense", AttackType, Melee, Ranged),
        ["defense_magique"] = new("defense", AttackType, Magic),
        ["defense_non_melee"] = new("defense", AttackType, Ranged, Magic),
        ["defense_non_distance"] = new("defense", AttackType, Melee, Magic),
        ["defense_non_magique"] = new("defense", AttackType, Melee, Ranged),
        ["connaissance_vie"] = Topics("medecine", "biologie", "poisons", "faune", "flore"),
        ["connaissance_technologie"] = Topics("machines", "reparations", "modifications", "crochetage", "piratage_magitek"),
        ["connaissance_monde"] = Topics("traditions", "administration", "geographie", "criminalite", "politique"),
        ["connaissance_arcane"] = Topics("etherologie", "histoire", "ecoles_de_magie"),
        ["etherologie"] = Topics("etherologie"),
        ["discretion"] = new("discretion"),
        ["intimidation"] = new("intimidation"),
        ["marchandage"] = new("marchandage"),
        ["alchimie"] = new("alchimie"),
        ["magitek"] = new("magitek"),
        ["deguisement"] = new("representation"),
    };

    /// <summary>Tous les contextes qui se traduisent.</summary>
    public static IReadOnlyCollection<string> Names { get; } = [.. Known.Keys];

    /// <summary>
    /// Traduit les contextes d'une action. Les contextes d'un même type décrivent un seul jet ;
    /// plusieurs valeurs possibles pour une même caractéristique donnent un jet par valeur.
    /// </summary>
    /// <param name="contexts">Contextes de l'action.</param>
    /// <returns>Un élément par jet possible. Vide si aucun contexte ne se traduit.</returns>
    public static IReadOnlyList<ActionDetails> Translate(IReadOnlyCollection<string> contexts)
        => contexts
            .Select(context => Known.GetValueOrDefault(context))
            .OfType<Meaning>()
            .GroupBy(meaning => meaning.TypeId)
            .SelectMany(Combine)
            .ToList();

    /// <summary>
    /// Écrit un jet au format de la 25.5. Une fiche enregistrée par cette version perd les précisions,
    /// mais garde ces contextes, que <see cref="Translate"/> relit.
    /// </summary>
    /// <param name="details">Jet à écrire.</param>
    /// <returns>Les contextes. Vide si la 25.5 ne connaît pas ce type d'action.</returns>
    public static IReadOnlyList<string> From(ActionDetails details)
        => Known
            .Where(context => context.Value.TypeId == details.TypeId && IsExact(context.Value, details))
            .Select(context => context.Key)
            .ToList();

    private static bool IsExact(Meaning meaning, ActionDetails details)
        => meaning.CharacteristicId is null
        || ((meaning.ValueIds.Count == 1 || meaning.IsDomain)
            && details.Values.TryGetValue(meaning.CharacteristicId, out var value)
            && meaning.ValueIds.Contains(value));

    private static IEnumerable<ActionDetails> Combine(IGrouping<string, Meaning> sameType)
    {
        var none = ImmutableDictionary<string, string>.Empty;
        // Une attaque de la 25.5 est une surprise seulement si elle le dit.
        IEnumerable<ImmutableDictionary<string, string>> rolls =
            [sameType.Key == "attaque" ? none.Add("surprise", "non") : none];

        var described = sameType.Where(meaning => meaning.CharacteristicId is not null);
        foreach (var characteristic in described.GroupBy(meaning => meaning.CharacteristicId!))
        {
            var values = PossibleValues(characteristic.Select(meaning => meaning.ValueIds).ToList());
            if (values.Count > 0)
                rolls = rolls.SelectMany(roll => values.Select(value => roll.SetItem(characteristic.Key, value)));
        }

        return rolls.Select(values => new ActionDetails(sameType.Key, values));
    }

    /// <summary>
    /// Une valeur précise l'emporte sur les contextes « non … », qui en acceptent plusieurs.
    /// Sans valeur précise, il reste celles que tous acceptent.
    /// </summary>
    private static IReadOnlyList<string> PossibleValues(IReadOnlyList<IReadOnlyList<string>> contexts)
    {
        var precise = contexts.Where(values => values.Count == 1).SelectMany(values => values).Distinct().ToList();
        return precise.Count > 0
            ? precise
            : contexts.Aggregate((left, right) => left.Intersect(right).ToList());
    }

    /// <summary>Domaine de connaissance de la 25.5, devenu plusieurs sujets.</summary>
    private static Meaning Topics(params string[] topicIds) => new("connaissance", "sujet", topicIds) { IsDomain = true };

    /// <summary>Ce que dit un contexte : un type d'action et, s'il précise une caractéristique, ses valeurs possibles.</summary>
    private sealed record Meaning(string TypeId, string? CharacteristicId = null, params IReadOnlyList<string> ValueIds)
    {
        /// <summary>Le contexte regroupe ses valeurs : l'une d'elles suffit pour l'écrire. Un contexte « non … » n'en est pas un.</summary>
        internal bool IsDomain { get; init; }
    }
}
