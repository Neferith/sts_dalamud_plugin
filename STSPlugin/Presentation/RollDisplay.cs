using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain.Dice;

namespace STSPlugin.Presentation;

/// <summary>Textes des jets communs à la zone de résultat et à l'historique.</summary>
public static class RollDisplay
{
    /// <summary>Nomme l'action d'un jet.</summary>
    /// <param name="actionName">Nom de l'action, ou null pour un jet sans action.</param>
    /// <returns>Le nom de l'action, ou « Jet libre ».</returns>
    public static string ActionName(string? actionName) => actionName ?? "Jet libre";

    /// <summary>Nomme un jet de l'historique, avec le trait dont le dé a remplacé le résultat.</summary>
    /// <param name="entry">Jet de l'historique.</param>
    /// <returns>« Attaque » ou « Attaque (Parieur) ».</returns>
    public static string HistoryName(RollEntry entry)
        => entry.ReplacedBy is { } trait ? $"{ActionName(entry.ActionName)} ({trait})" : ActionName(entry.ActionName);

    /// <summary>Écrit un nombre de réussites en toutes lettres.</summary>
    /// <param name="successes">Nombre de réussites.</param>
    /// <returns>Le texte accordé.</returns>
    public static string SuccessLabel(int successes) => successes switch
    {
        0 => "Aucune réussite",
        1 => "1 réussite",
        _ => FormattableString.Invariant($"{successes} réussites"),
    };

    /// <summary>Donne le rôle de couleur d'un nombre de réussites.</summary>
    /// <param name="successes">Nombre de réussites.</param>
    /// <returns>Erreur à 0, normal à 1, succès dès 2.</returns>
    public static TextTone SuccessTone(int successes) => successes switch
    {
        0 => TextTone.Error,
        1 => TextTone.Normal,
        _ => TextTone.Success,
    };

    /// <summary>Écrit un nombre avec son signe.</summary>
    /// <param name="value">Nombre à écrire.</param>
    /// <returns>« +2 », « 0 » ou « -2 ».</returns>
    public static string Signed(int value) => value switch
    {
        > 0 => FormattableString.Invariant($"+{value}"),
        < 0 => FormattableString.Invariant($"-{Math.Abs(value)}"),
        _ => "0",
    };

    /// <summary>Écrit les rerolls qui ne valent que pour l'action en cours.</summary>
    /// <param name="rerolls">Rerolls restants, par trait.</param>
    /// <returns>« , +1 Ul'dien », ou un texte vide.</returns>
    public static string ActionRerolls(IReadOnlyList<ActionReroll> rerolls)
        => string.Concat(rerolls.Select(reroll => FormattableString.Invariant($", +{reroll.Left} {reroll.TraitName}")));

    /// <summary>Explique l'effet du modificateur du MJ sur le palier.</summary>
    /// <param name="modifier">Modificateur du MJ.</param>
    /// <param name="rankPalier">Palier du rang seul.</param>
    /// <param name="basePalier">Palier du rang et du modificateur, donné par le moteur.</param>
    /// <returns>Les limites si le modificateur est nul, sinon le changement de palier.</returns>
    public static string ModifierHint(int modifier, int rankPalier, int basePalier) => modifier == 0
        ? "de -3 à +3"
        : FormattableString.Invariant($"Palier {basePalier}+ au lieu de {rankPalier}+");
}
