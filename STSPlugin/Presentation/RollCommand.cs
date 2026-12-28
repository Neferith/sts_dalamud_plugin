using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;

namespace STSPlugin.Presentation;

/// <summary>Commande « /sts roll » : une action, puis une précision facultative.</summary>
/// <param name="Action">Action reconnue, ou null.</param>
/// <param name="Precision">Texte écrit après l'action, ou vide.</param>
public sealed record RollCommand(RollAction? Action, string Precision)
{
    /// <summary>Lit ce qui suit « roll ».</summary>
    /// <param name="arguments">Texte écrit par le joueur.</param>
    /// <param name="actions">Actions du personnage.</param>
    /// <returns>L'action dont l'identifiant commence le texte, et le reste.</returns>
    public static RollCommand Parse(string arguments, IReadOnlyList<RollAction> actions)
    {
        var text = arguments.Trim();
        // Le plus long d'abord : un identifiant peut en commencer un autre.
        var action = actions
            .Where(action => action.Id.Length > 0
                && (text == action.Id || text.StartsWith(action.Id + " ", StringComparison.Ordinal)))
            .MaxBy(action => action.Id.Length);

        return new RollCommand(action, action is null ? string.Empty : text[action.Id.Length..].Trim());
    }

    /// <summary>Cherche le jet que désigne une précision, sans tenir compte des accents.</summary>
    /// <param name="choice">Jets possibles.</param>
    /// <param name="precision">Texte écrit par le joueur : un nom, ou une partie qui suffit à le reconnaître.</param>
    /// <returns>Le jet, ou null si la précision est absente, inconnue ou ambiguë.</returns>
    public static RollChoiceOption? FindOption(RollChoice choice, string precision)
    {
        var text = precision.Replace('_', ' ').Trim();
        if (text.Length == 0) return null;

        if (choice.Options.FirstOrDefault(option => TextSearch.AreSame(text, option.Label)) is { } exact)
            return exact;

        return choice.Options.Where(option => TextSearch.Matches(text, option.Label)).ToList() is [var only] ? only : null;
    }

    /// <summary>Demande la précision qui manque.</summary>
    /// <param name="action">Action écrite par le joueur.</param>
    /// <param name="choice">Jets possibles.</param>
    /// <returns>Le message, avec chaque choix.</returns>
    public static string AskMessage(RollAction action, RollChoice choice)
    {
        var labels = choice.Options.Select(option => option.Label.ToLowerInvariant()).ToList();
        return $"Précisez le jet après « /sts roll {action.Id} » : {string.Join(", ", labels.SkipLast(1))} ou {labels[^1]}.";
    }
}
