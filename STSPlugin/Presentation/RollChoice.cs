using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Dice;
using STS.Domain;

namespace STSPlugin.Presentation;

/// <summary>Un des jets proposés au joueur.</summary>
/// <param name="Label">Ce qui le distingue des autres (ex : « À distance »).</param>
/// <param name="Action">Action prête à lancer, avec ce jet dans son nom.</param>
/// <param name="Hint">Effet des traits du personnage, ou vide.</param>
/// <param name="HintTone">Couleur de l'effet.</param>
/// <param name="IsLast">Indique le dernier choix du joueur pour cette action.</param>
public sealed record RollChoiceOption(string Label, RollAction Action, string Hint, TextTone HintTone, bool IsLast);

/// <summary>Question posée avant de lancer une action qui ne dit pas tout.</summary>
/// <param name="ActionName">Nom de l'action.</param>
/// <param name="Question">Ce qu'il faut choisir (ex : « Type d'attaque »).</param>
/// <param name="Options">Jets proposés, dans l'ordre des règles.</param>
public sealed record RollChoice(string ActionName, string Question, IReadOnlyList<RollChoiceOption> Options)
{
    // Aucun dé à 0 : seuls comptent les effets connus avant de lancer.
    private static readonly DiceSet NeutralDice = new([1, 1, 1]);

    /// <summary>Prépare la question d'une action.</summary>
    /// <param name="action">Action cliquée.</param>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <param name="traits">Traits actifs du personnage.</param>
    /// <param name="lastLabel">Dernier choix pour cette action, ou null.</param>
    /// <returns>La question, ou null si l'action peut partir tout de suite.</returns>
    public static RollChoice? Create(
        RollAction action, ActionCatalog catalog, IReadOnlyList<Trait> traits, string? lastLabel)
    {
        var rolls = catalog.PossibleRolls(action);
        if (rolls.Count < 2) return null;

        var isSingleType = rolls.All(roll => roll.TypeId == rolls[0].TypeId);
        var asked = rolls
            .GroupBy(roll => roll.TypeId)
            .ToDictionary(sameType => sameType.Key, sameType => Differences(sameType.ToList(), catalog));
        var question = isSingleType && asked[rolls[0].TypeId] is [var only]
            ? catalog.FindCharacteristic(only)?.Name
            : null;

        return new RollChoice(action.Name, question ?? "Quel jet ?", rolls.Select(CreateOption).ToList());

        RollChoiceOption CreateOption(ActionDetails roll)
        {
            var values = asked[roll.TypeId].Select(id => catalog.ValueName(id, roll.Values[id]));
            var type = catalog.FindType(roll.TypeId)?.Name ?? roll.TypeId;
            var label = string.Join(" · ", isSingleType ? values : values.Prepend(type));

            var ready = catalog.Specify(action, roll);
            ready.Name = $"{action.Name} · {label}";
            var (hint, tone) = DescribeEffects(TraitEffectResolver.Resolve(traits, ready, NeutralDice, NullStsLogger.Instance));
            return new RollChoiceOption(label, ready, hint, tone, label == lastLabel);
        }
    }

    /// <summary>Prépare une action qui ne pose pas de question.</summary>
    /// <param name="action">Action cliquée.</param>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>L'action et les prérequis de son type, ou l'action telle quelle si les règles ne la connaissent pas.</returns>
    public static RollAction Ready(RollAction action, ActionCatalog catalog)
        => catalog.PossibleRolls(action) is [var roll] ? catalog.Specify(action, roll) : action;

    /// <summary>Écrit le libellé du bouton d'une action.</summary>
    /// <param name="action">Action affichée.</param>
    /// <param name="catalog">Types d'action des règles.</param>
    /// <returns>Le nom, suivi de trois points si l'action pose une question.</returns>
    public static string ButtonLabel(RollAction action, ActionCatalog catalog)
        => catalog.PossibleRolls(action).Count > 1 ? action.Name + "…" : action.Name;

    /// <summary>Caractéristiques dont la valeur change d'un jet à l'autre.</summary>
    private static IReadOnlyList<string> Differences(IReadOnlyList<ActionDetails> rolls, ActionCatalog catalog)
        => (catalog.FindType(rolls[0].TypeId)?.Characteristics ?? [])
            .Select(used => used.CharacteristicId)
            .Where(id => rolls.All(roll => roll.Values.ContainsKey(id))
                && rolls.Select(roll => roll.Values[id]).Distinct().Count() > 1)
            .ToList();

    private static (string Text, TextTone Tone) DescribeEffects(AppliedTraitEffects effects)
    {
        var successes = effects.BonusSuccesses - effects.MalusSuccesses;
        var mode = effects.ForcedMode switch
        {
            RollMode.Avantage => "Avantage",
            RollMode.Desavantage => "Désavantage",
            _ => string.Empty,
        };

        if (successes != 0)
        {
            var text = $"{RollDisplay.Signed(successes)} {(Math.Abs(successes) > 1 ? "réussites" : "réussite")}";
            return (
                mode.Length == 0 ? text : $"{text}, {mode.ToLowerInvariant()}",
                successes > 0 ? TextTone.Success : TextTone.Warning);
        }

        return (mode, effects.ForcedMode switch
        {
            RollMode.Avantage => TextTone.Success,
            RollMode.Desavantage => TextTone.Warning,
            _ => TextTone.Muted,
        });
    }
}
