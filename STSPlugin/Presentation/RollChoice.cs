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

/// <summary>Valeur déjà choisie, que le joueur peut changer avant de lancer.</summary>
/// <param name="CharacteristicId">Identifiant de la caractéristique.</param>
/// <param name="Name">Nom affiché (ex : « Créature »).</param>
/// <param name="ValueIds">Identifiants des valeurs, dans l'ordre des règles.</param>
/// <param name="Labels">Noms des valeurs, dans le même ordre.</param>
/// <param name="Selected">Index de la valeur choisie.</param>
public sealed record RollSetting(
    string CharacteristicId, string Name, IReadOnlyList<string> ValueIds, IReadOnlyList<string> Labels, int Selected);

/// <summary>Question posée avant de lancer une action qui ne dit pas tout.</summary>
/// <param name="ActionName">Nom de l'action.</param>
/// <param name="Question">Ce qu'il faut choisir (ex : « Type d'attaque »).</param>
/// <param name="Settings">Valeurs déjà choisies : celles que les règles donnent par défaut.</param>
/// <param name="Options">Jets proposés, dans l'ordre des règles, sauf pour une longue liste.</param>
public sealed record RollChoice(
    string ActionName, string Question, IReadOnlyList<RollSetting> Settings, IReadOnlyList<RollChoiceOption> Options)
{
    private const int LongListSize = 8;

    // Aucun dé à 0 : seuls comptent les effets connus avant de lancer.
    private static readonly DiceSet NeutralDice = new([1, 1, 1]);

    private Func<string, string, RollChoice>? Change { get; init; }

    /// <summary>Indique une longue liste : les jets favorables passent alors devant les autres.</summary>
    public bool IsLong => Options.Count > LongListSize;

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
        return rolls.Count < 2 ? null : Create(action, rolls, rolls, catalog, traits, lastLabel);
    }

    /// <summary>Change une valeur déjà choisie.</summary>
    /// <param name="setting">Réglage à changer.</param>
    /// <param name="index">Index de la nouvelle valeur.</param>
    /// <returns>La même question, avec les jets et l'effet des traits à jour.</returns>
    public RollChoice Select(RollSetting setting, int index)
        => Change?.Invoke(setting.CharacteristicId, setting.ValueIds[index]) ?? this;

    private static RollChoice Create(
        RollAction action,
        IReadOnlyList<ActionDetails> original,
        IReadOnlyList<ActionDetails> rolls,
        ActionCatalog catalog,
        IReadOnlyList<Trait> traits,
        string? lastLabel)
    {
        var isSingleType = rolls.All(roll => roll.TypeId == rolls[0].TypeId);
        var asked = rolls
            .GroupBy(roll => roll.TypeId)
            .ToDictionary(sameType => sameType.Key, sameType => Differences(sameType.ToList(), catalog));
        var question = isSingleType && asked[rolls[0].TypeId] is [var only]
            ? catalog.FindCharacteristic(only)?.Name
            : null;
        var settings = isSingleType ? CreateSettings(rolls[0], asked[rolls[0].TypeId], catalog) : [];

        var options = rolls.Select(CreateOption);
        if (rolls.Count > LongListSize)
            options = options.OrderByDescending(option => option.HintTone == TextTone.Success);

        return new RollChoice(action.Name, question ?? "Quel jet ?", settings, options.ToList())
        {
            Change = (characteristicId, valueId) => Create(
                action,
                original,
                rolls.Select(roll => roll.With(characteristicId, valueId)).ToList(),
                catalog,
                traits,
                lastLabel),
        };

        RollChoiceOption CreateOption(ActionDetails roll)
        {
            var values = asked[roll.TypeId].Select(id => catalog.ValueName(id, roll.Values[id]));
            var type = catalog.FindType(roll.TypeId)?.Name ?? roll.TypeId;
            var label = string.Join(" · ", isSingleType ? values : values.Prepend(type));
            // Seulement ce que le joueur a changé : l'action dit déjà le reste.
            var changed = settings
                .Where(setting => original[0].Values[setting.CharacteristicId] != roll.Values[setting.CharacteristicId])
                .Select(setting => setting.Labels[setting.Selected]);

            var ready = catalog.Specify(action, roll);
            ready.Name = string.Join(" · ", [action.Name, label, .. changed]);
            var (hint, tone) = DescribeEffects(
                TraitEffectResolver.Resolve(traits, ready, NeutralDice, NullStsLogger.Instance),
                TraitEffectResolver.PalierReduction(traits, ready, isReroll: false).Value);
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

    /// <summary>Valeurs qui ont un défaut dans les règles, et que la question ne demande pas déjà.</summary>
    private static IReadOnlyList<RollSetting> CreateSettings(
        ActionDetails roll, IReadOnlyList<string> asked, ActionCatalog catalog)
        => (catalog.FindType(roll.TypeId)?.Characteristics ?? [])
            .Where(used => used.DefaultValueId is not null && !asked.Contains(used.CharacteristicId))
            .Select(used => catalog.FindCharacteristic(used.CharacteristicId))
            .OfType<ActionCharacteristic>()
            .Select(characteristic => CreateSetting(characteristic, roll.Values[characteristic.Id]))
            .Where(setting => setting.Labels.Count > 1 && setting.Selected >= 0)
            .ToList();

    private static RollSetting CreateSetting(ActionCharacteristic characteristic, string selectedId)
    {
        var ids = characteristic.Values.Select(value => value.Id).ToList();
        return new RollSetting(
            characteristic.Id,
            characteristic.Name,
            ids,
            characteristic.Values.Select(value => value.Name).ToList(),
            ids.IndexOf(selectedId));
    }

    private static (string Text, TextTone Tone) DescribeEffects(AppliedTraitEffects effects, int palierReduction)
    {
        var (text, tone) = DescribeEffects(effects);
        if (palierReduction == 0) return (text, tone);

        var palier = $"palier {RollDisplay.Signed(-palierReduction)}";
        return text.Length == 0 ? ($"Palier {RollDisplay.Signed(-palierReduction)}", TextTone.Success) : ($"{text}, {palier}", tone);
    }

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
