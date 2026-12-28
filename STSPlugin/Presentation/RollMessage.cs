using System.Collections.Generic;
using Sts.Domain.Dice;

namespace STSPlugin.Presentation;

/// <summary>Texte du résultat écrit dans le chat.</summary>
public static class RollMessage
{
    private const string Example =
        "[STS] Vétéran [Attaque à distance] · (7 · 3 · 0) · palier 5+"
        + " · +2 (Spécialiste à distance, Pistolero) → 4 succès";

    /// <summary>Donne le message qui serait écrit : celui du dernier jet, sinon un exemple.</summary>
    /// <param name="rankLabel">Nom du rang.</param>
    /// <param name="modifier">Modificateur du MJ.</param>
    /// <param name="result">Dernier résultat, ou null.</param>
    /// <returns>Le message, sans le canal.</returns>
    public static string Preview(string rankLabel, int modifier, RollResult? result)
        => result is null ? Example : Build(rankLabel, modifier, result);

    /// <summary>Construit le message. SceneLog reconnaît ce texte : ne pas le changer.</summary>
    /// <param name="rankLabel">Nom du rang.</param>
    /// <param name="modifier">Modificateur du MJ.</param>
    /// <param name="result">Résultat annoncé.</param>
    /// <returns>Le message, sans le canal.</returns>
    public static string Build(string rankLabel, int modifier, RollResult result)
    {
        var dice = $"({result.Chosen.ToDisplayString()})";
        var actionPart = result.Action != null ? $" [{result.Action.Name}]" : "";
        var res = result.Successes == 0 ? "Échec total"
                       : result.Successes == 1 ? "1 succès"
                       : $"{result.Successes} succès";
        var mod = modifier != 0
                       ? $" modif {(modifier > 0 ? "+" : "")}{modifier}"
                       : "";

        if (result.Replacement is { } die)
            return $"[STS] {rankLabel}{actionPart} · dé {die.Faces} ({die.TraitName}) : {die.Value} → {res}";

        string traitPart = "";
        if (result.TraitEffects.BonusSuccesses > 0 || result.TraitEffects.MalusSuccesses > 0)
        {
            var parts = new List<string>();
            if (result.TraitEffects.BonusSuccesses > 0)
            {
                var names = string.Join(", ", result.TraitEffects.BonusTraitNames);
                parts.Add($"+{result.TraitEffects.BonusSuccesses} ({names})");
            }
            if (result.TraitEffects.MalusSuccesses > 0)
            {
                var names = string.Join(", ", result.TraitEffects.MalusTraitNames);
                parts.Add($"-{result.TraitEffects.MalusSuccesses} ({names})");
            }
            traitPart = $" · {string.Join(" ", parts)}";
        }

        var bonusPart = result.SuccessBonus > 0 ? $" · bonus +{result.SuccessBonus}" : "";
        return $"[STS] {rankLabel}{actionPart}{mod} · {dice} · palier {result.Palier}+{traitPart}{bonusPart} → {res}";
    }
}
