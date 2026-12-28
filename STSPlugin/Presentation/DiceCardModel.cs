using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Dice;

namespace STSPlugin.Presentation;

/// <summary>État du moteur et de l'attente, lu par la zone de résultat.</summary>
/// <param name="State">État du moteur.</param>
/// <param name="Result">Dernier résultat, ou null.</param>
/// <param name="RequestedAction">Nom de la dernière action lancée, ou null pour un jet libre.</param>
/// <param name="HasNoResponse">Indique que le dernier /random est resté sans réponse.</param>
/// <param name="IsRerollBlocked">Indique que le jet initial sans réponse interdit le reroll.</param>
/// <param name="EffectivePalier">Palier du prochain jet, donné par le moteur.</param>
/// <param name="RerollsLeft">Rerolls restants.</param>
/// <param name="RerollsTotal">Rerolls de l'event.</param>
/// <param name="ActionRerolls">Rerolls restants pour l'action de ce jet seulement, ou null.</param>
/// <param name="FirstSet">Premier set déjà reçu pendant l'attente du second /random, ou null.</param>
/// <param name="Replacement">Dé proposé à la place du jet raté, ou null.</param>
/// <param name="PendingFaces">Faces du dé de remplacement attendu, ou null.</param>
/// <param name="IsCoolingDown">Indique que le dernier /random est trop récent pour en lancer un autre.</param>
public sealed record DiceCardInput(
    EngineState State,
    RollResult? Result,
    string? RequestedAction,
    bool HasNoResponse,
    bool IsRerollBlocked,
    int EffectivePalier,
    int RerollsLeft,
    int RerollsTotal,
    IReadOnlyList<ActionReroll>? ActionRerolls = null,
    DiceSet? FirstSet = null,
    ReplacementOffer? Replacement = null,
    int? PendingFaces = null,
    bool IsCoolingDown = false);

/// <summary>Dé qu'un trait propose à la place d'un jet raté.</summary>
/// <param name="TraitId">Identifiant du trait.</param>
/// <param name="TraitName">Nom du trait.</param>
/// <param name="Faces">Nombre de faces.</param>
public sealed record ReplacementOffer(string TraitId, string TraitName, int Faces);

/// <summary>Texte accompagné de son rôle de couleur.</summary>
/// <param name="Text">Texte affiché.</param>
/// <param name="Tone">Rôle du texte.</param>
public sealed record DiceCardText(string Text, TextTone Tone);

/// <summary>Dé affiché dans la zone de résultat.</summary>
/// <param name="Text">Chiffre, « – » au repos ou « ? » pendant l'attente.</param>
/// <param name="Succeeded">Indique si le dé atteint le palier.</param>
public sealed record DiceCardDie(string Text, bool Succeeded);

/// <summary>Contenu de la zone de résultat. Affiche ce que le moteur rend, sans recalculer de règle.</summary>
/// <param name="Title">Action ou état affiché en haut à gauche.</param>
/// <param name="Palier">Palier affiché en haut à droite.</param>
/// <param name="Dice">Les trois dés, ou le seul qui les remplace.</param>
/// <param name="Messages">Textes à droite des dés, sans résultat.</param>
/// <param name="Successes">Nombre de réussites en grand, ou null sans résultat.</param>
/// <param name="TraitLine">Part des dés et des traits, ou null si aucun trait n'a joué.</param>
/// <param name="TraitNames">Noms des traits qui ont joué, ou null.</param>
/// <param name="ModeLine">Set écarté par le mode, ou modes annulés, ou null.</param>
/// <param name="RerollLabel">Libellé du bouton de reroll.</param>
/// <param name="CanReroll">Indique si le reroll est possible.</param>
/// <param name="RerollDisabledReason">Raison du reroll impossible, ou null si elle est évidente.</param>
/// <param name="IsWaiting">Indique que les dés sont attendus, pour les animer.</param>
/// <param name="ReplacementLabel">Libellé du bouton qui remplace un jet raté, ou null s'il n'y en a pas.</param>
/// <param name="CanReplace">Indique si ce bouton peut être cliqué tout de suite.</param>
public sealed record DiceCardModel(
    DiceCardText Title,
    int Palier,
    IReadOnlyList<DiceCardDie> Dice,
    IReadOnlyList<DiceCardText> Messages,
    DiceCardText? Successes,
    string? TraitLine,
    string? TraitNames,
    string? ModeLine,
    string RerollLabel,
    bool CanReroll,
    string? RerollDisabledReason,
    bool IsWaiting = false,
    string? ReplacementLabel = null,
    bool CanReplace = false)
{
    /// <summary>Résume le jet en quelques mots, pour la barre de raccourcis.</summary>
    /// <param name="input">État du moteur et de l'attente.</param>
    /// <returns>Le résumé, ou null si rien n'a été lancé.</returns>
    public static DiceCardText? Summarize(DiceCardInput input)
    {
        if (input.State == EngineState.WaitingDice)
            return new DiceCardText("En attente…", TextTone.Warning);

        return input.HasNoResponse
            ? new DiceCardText("Pas de réponse", TextTone.Warning)
            : CreateContent(input).Successes;
    }

    /// <summary>Construit le contenu de la zone selon l'état du jet.</summary>
    /// <param name="input">État du moteur et de l'attente.</param>
    /// <returns>Le contenu à dessiner.</returns>
    public static DiceCardModel Create(DiceCardInput input)
    {
        var obstacle = RerollObstacle(input);
        return CreateContent(input) with
        {
            RerollLabel = input.Result?.Replacement is { } replacement
                ? $"Le dé {replacement.Faces} est définitif"
                : FormattableString.Invariant(
                    $"Reroll des 3 dés ({input.RerollsLeft} sur {input.RerollsTotal}{RollDisplay.ActionRerolls(input.ActionRerolls ?? [])})"),
            CanReroll = input.Result is not null && obstacle is null,
            RerollDisabledReason = obstacle,
            IsWaiting = input.State == EngineState.WaitingDice,
            ReplacementLabel = input.Replacement is { } offer && input.State != EngineState.WaitingDice
                ? $"{offer.TraitName} : lancer un dé {offer.Faces}"
                : null,
            CanReplace = !input.IsCoolingDown,
        };
    }

    private static DiceCardModel CreateContent(DiceCardInput input)
    {
        if (input.State == EngineState.WaitingDice && input.FirstSet is { } first)
            return WithoutResult(
                input,
                RequestedTitle(input),
                "?",
                new DiceCardText("En attente du second /random", TextTone.Warning),
                new DiceCardText($"Premier : {first.ToDisplayString()}", TextTone.Muted));

        if (input.State == EngineState.WaitingDice && input.PendingFaces is { } faces)
            return WithoutResult(
                input,
                RequestedTitle(input),
                "?",
                new DiceCardText($"En attente du /random {faces}", TextTone.Warning),
                new DiceCardText("Sans réponse après 5 s, vous pourrez relancer.", TextTone.Muted)) with
            {
                Dice = [new DiceCardDie("?", false)],
            };

        if (input.State == EngineState.WaitingDice)
            return WithoutResult(
                input,
                RequestedTitle(input),
                "?",
                new DiceCardText("En attente du /random", TextTone.Warning),
                new DiceCardText("Sans réponse après 5 s, vous pourrez relancer.", TextTone.Muted));

        if (input.HasNoResponse)
            return WithoutResult(
                input,
                RequestedTitle(input),
                "?",
                new DiceCardText("Pas de réponse au /random.", TextTone.Warning),
                new DiceCardText(
                    input.IsRerollBlocked ? "Relancez l'action." : "Vous pouvez recommencer, rien n'est perdu.",
                    TextTone.Muted));

        if (input.Result is { } result)
            return WithResult(result);

        return WithoutResult(
            input,
            new DiceCardText("Prêt à lancer", TextTone.Label),
            "–",
            new DiceCardText("Choisissez une action ou un jet libre.", TextTone.Muted));
    }

    private static DiceCardText RequestedTitle(DiceCardInput input)
        => new(RollDisplay.ActionName(input.RequestedAction), TextTone.Normal);

    private static DiceCardModel WithoutResult(
        DiceCardInput input,
        DiceCardText title,
        string dieText,
        params DiceCardText[] messages)
        => new(
            title,
            input.EffectivePalier,
            Enumerable.Repeat(new DiceCardDie(dieText, false), 3).ToList(),
            messages,
            Successes: null,
            TraitLine: null,
            TraitNames: null,
            ModeLine: null,
            RerollLabel: string.Empty,
            CanReroll: false,
            RerollDisabledReason: null);

    private static DiceCardModel WithResult(RollResult result)
        => new(
            new DiceCardText(RollDisplay.ActionName(result.Action?.Name), TextTone.Normal),
            result.Palier,
            result.Replacement is { } replacement
                ? [new DiceCardDie(FormattableString.Invariant($"{replacement.Value}"), true)]
                : result.Chosen.Values
                    .Select(value => new DiceCardDie(DiceSet.Display(value), IsSuccess(value, result)))
                    .ToList(),
            [],
            new DiceCardText(
                RollDisplay.SuccessLabel(result.Successes),
                RollDisplay.SuccessTone(result.Successes)),
            DescribeTraits(result),
            result.Replacement?.TraitName ?? JoinTraitNames(result.TraitEffects),
            result.Replacement is null ? DescribeMode(result) : null,
            RerollLabel: string.Empty,
            CanReroll: false,
            RerollDisabledReason: null);

    private static string? RerollObstacle(DiceCardInput input)
    {
        if (input.State == EngineState.WaitingDice)
            return "En attente du /random.";
        if (input.Result?.Replacement is not null)
            return "Un jet remplacé ne se relance pas.";
        if (input.IsCoolingDown)
            return "Une seconde entre deux jets.";
        if (input.IsRerollBlocked)
            return "Relancez d'abord l'action.";
        return input.RerollsLeft <= 0 && input.ActionRerolls is not { Count: > 0 } ? "Plus de rerolls pour cet event." : null;
    }

    private static bool IsSuccess(int value, RollResult result) => value >= result.Palier;

    private static string? DescribeTraits(RollResult result)
    {
        if (result.Replacement is { } replacement)
            return $"Dé {replacement.Faces}, à la place du jet raté";

        var bonus = result.TraitEffects.BonusSuccesses;
        var malus = result.TraitEffects.MalusSuccesses;
        var parts = new List<string>();
        if (bonus > 0)
            parts.Add(RollDisplay.Signed(bonus));
        if (malus > 0)
            parts.Add(RollDisplay.Signed(-malus));

        var reduction = result.TraitEffects.PalierReduction;
        var groups = new List<string>();
        if (parts.Count > 0)
            groups.Add($"{string.Join(" et ", parts)} par les traits");
        if (result.SuccessBonus > 0)
            groups.Add($"{RollDisplay.Signed(result.SuccessBonus)} de bonus");
        if (groups.Count == 0)
            return reduction > 0 ? $"Palier {RollDisplay.Signed(-reduction)} pour ce jet" : null;

        var line = $"{result.RawSuccesses} aux dés, {string.Join(", ", groups)}";
        return reduction > 0 ? $"{line}, palier {RollDisplay.Signed(-reduction)}" : line;
    }

    private static string? JoinTraitNames(AppliedTraitEffects effects)
    {
        var names = effects.BonusTraitNames
            .Concat(effects.MalusTraitNames)
            .Concat(effects.PalierTraitNames)
            .Distinct().ToList();
        return names.Count == 0 ? null : string.Join(", ", names);
    }

    private static string? DescribeMode(RollResult result)
    {
        if (result.ModesCancelled)
            return "Avantage et désavantage s'annulent.";
        if (result.Rejected is not { } rejected)
            return null;

        var mode = result.Mode == RollMode.Avantage ? "Avantage" : "Désavantage";
        var origin = result.TraitEffects.ForcedMode is null ? string.Empty : " imposé par un trait";
        var successes = rejected.Values.Count(value => IsSuccess(value, result));
        var count = successes == 0 ? "aucune réussite" : RollDisplay.SuccessLabel(successes);
        return $"{mode}{origin}, set écarté : {rejected.ToDisplayString()} ({count})";
    }
}
