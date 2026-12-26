using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Sts.Domain;

namespace STSPlugin.Presentation;

/// <summary>Contexte de jet proposé pour une action personnalisée.</summary>
/// <param name="Id">Identifiant reconnu par les traits.</param>
/// <param name="Label">Nom affiché.</param>
public sealed record RollContextOption(string Id, string Label);

/// <summary>Liste et nomme les contextes de jet connus.</summary>
public static class RollContexts
{
    private static readonly StringComparer NameComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), ignoreCase: true);

    /// <summary>Rassemble les contextes des actions et des traits, sans doublon, triés par nom.</summary>
    /// <param name="actions">Actions des règles.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <returns>Les contextes à proposer.</returns>
    public static IReadOnlyList<RollContextOption> List(IEnumerable<RollAction> actions, IEnumerable<Trait> traits)
    {
        var allActions = actions.ToList();
        var names = allActions
            .GroupBy(action => action.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);

        return allActions
            .SelectMany(action => action.Contexts)
            .Concat(traits
                .SelectMany(trait => trait.Effects ?? [])
                .Select(effect => effect.Context)
                .OfType<string>())
            .Distinct()
            .Select(id => new RollContextOption(id, names.GetValueOrDefault(id) ?? id.Replace('_', ' ')))
            .OrderBy(option => option.Label, NameComparer)
            .ToList();
    }

    /// <summary>Résume les contextes choisis.</summary>
    /// <param name="options">Contextes proposés.</param>
    /// <param name="selected">Identifiants choisis.</param>
    /// <returns>Les noms choisis dans l'ordre proposé, ou une invitation à choisir.</returns>
    public static string Summary(IReadOnlyList<RollContextOption> options, IReadOnlySet<string> selected)
    {
        var labels = options
            .Where(option => selected.Contains(option.Id))
            .Select(option => option.Label)
            .ToList();
        return labels.Count == 0 ? "Aucun jet choisi" : string.Join(", ", labels);
    }
}
