using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Repository;

namespace STSPlugin.Presentation;

/// <summary>Textes de la fiche.</summary>
public static class SheetTexts
{
    /// <summary>Décrit un niveau de réputation.</summary>
    /// <param name="level">Niveau de réputation.</param>
    /// <returns>« Reconnu (+6) » : erreur si négatif, succès à partir de 6.</returns>
    public static (string Text, TextTone Tone) ReputationLevel(int level)
    {
        var tone = level switch
        {
            < 0 => TextTone.Error,
            >= 6 => TextTone.Success,
            _ => TextTone.Normal,
        };
        return ($"{Reputation.GetLabel(level)} ({RollDisplay.Signed(level)})", tone);
    }

    /// <summary>Décrit ce que donne une certification.</summary>
    /// <param name="certification">Certification.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <param name="abilities">Compétences des règles.</param>
    /// <returns>Le trait débloqué et les points offerts, ou un texte vide.</returns>
    public static string CertificationGrant(
        Certification certification, TraitRepository traits, AbilityRepository abilities)
    {
        var grants = new List<string>();
        if (certification.LinkedOriginTraitId is { } traitId)
            grants.Add($"Trait : {traits.GetById(traitId)?.Name ?? traitId}");
        if (certification.LinkedAbilityId is { } abilityId && certification.FreePoints > 0)
        {
            grants.Add($"{FreePoints(certification.FreePoints)} : {abilities.GetById(abilityId)?.Name ?? abilityId}");
        }

        return string.Join(", ", grants);
    }

    /// <summary>Écrit une limite d'usage.</summary>
    /// <param name="limit">Limite d'usage.</param>
    /// <returns>« 1 fois par combat », ou null si l'usage est libre.</returns>
    public static string? UsageLimit(UsageLimit limit) => limit switch
    {
        Sts.Domain.UsageLimit.OncePerCombat => "1 fois par combat",
        Sts.Domain.UsageLimit.TwicePerCombat => "2 fois par combat",
        Sts.Domain.UsageLimit.OncePerEvent => "1 fois par event",
        Sts.Domain.UsageLimit.TwicePerEvent => "2 fois par event",
        Sts.Domain.UsageLimit.ThreeTimesPerEvent => "3 fois par event",
        _ => null,
    };

    /// <summary>Écrit le nombre de traits équipés.</summary>
    /// <param name="equipped">Traits équipés.</param>
    /// <param name="slots">Emplacements du rang.</param>
    /// <returns>« 3 sur 4 », en attention si le nombre dépasse les emplacements.</returns>
    public static (string Text, TextTone Tone) TraitSlots(int equipped, int slots)
        => ($"{equipped} sur {slots}", equipped > slots ? TextTone.Warning : TextTone.Normal);

    /// <summary>Écrit les points de compétence restants.</summary>
    /// <param name="granted">Points accordés par le MJ.</param>
    /// <param name="spent">Points dépensés.</param>
    /// <returns>« 2 points restants sur 10 », en attention si les dépenses dépassent les points.</returns>
    public static (string Text, TextTone Tone) RemainingPoints(int granted, int spent)
    {
        if (spent > granted)
            return ($"{Points(spent)} {(spent > 1 ? "dépensés" : "dépensé")} sur {granted}", TextTone.Warning);

        var remaining = granted - spent;
        return ($"{Points(remaining)} {(remaining > 1 ? "restants" : "restant")} sur {granted}", TextTone.Normal);
    }

    /// <summary>Écrit les points offerts par les certifications.</summary>
    /// <param name="points">Points offerts.</param>
    /// <returns>« 1 point offert » ou « 2 points offerts ».</returns>
    public static string FreePoints(int points)
        => points > 1 ? $"{points} points offerts" : $"{points} point offert";

    /// <summary>Écrit le prix d'une compétence à apprendre.</summary>
    /// <param name="startLevel">Niveau obtenu.</param>
    /// <param name="cost">Points à dépenser.</param>
    /// <returns>« Coûte 1 point », « Offert » ou « Niveau 3, coûte 2 points ».</returns>
    public static string LearningCost(int startLevel, int cost)
    {
        if (startLevel > 1)
            return cost == 0 ? $"Niveau {startLevel}, offert" : $"Niveau {startLevel}, coûte {Points(cost)}";
        return cost == 0 ? "Offert" : $"Coûte {Points(cost)}";
    }

    /// <summary>Décrit une compétence au niveau atteint.</summary>
    /// <param name="ability">Compétence.</param>
    /// <param name="level">Niveau atteint.</param>
    /// <param name="allLevels">Vrai pour décrire tous les niveaux acquis.</param>
    /// <returns>La description du niveau, ou une ligne par niveau acquis.</returns>
    public static string AbilityDescription(Ability ability, int level, bool allLevels)
    {
        var acquired = ability.Levels.Where(item => item.Level <= level).OrderBy(item => item.Level).ToList();
        if (acquired.Count == 0)
        {
            var first = ability.Levels.MinBy(item => item.Level);
            return first is null ? string.Empty : $"À partir du niveau {first.Level} : {first.Description}";
        }

        if (!allLevels || acquired.Count == 1)
            return acquired[^1].Description;

        return string.Join("\n", acquired.Select(item => $"Niveau {item.Level} : {item.Description}"));
    }

    /// <summary>Écrit un nombre de points dépensés.</summary>
    /// <param name="points">Nombre de points.</param>
    /// <returns>« 1 dépensé » ou « 8 dépensés ».</returns>
    public static string SpentPoints(int points) => points > 1 ? $"{points} dépensés" : $"{points} dépensé";

    /// <summary>Écrit un nombre de points.</summary>
    /// <param name="count">Nombre de points.</param>
    /// <returns>« 1 point » ou « 2 points ».</returns>
    public static string Points(int count) => count > 1 ? $"{count} points" : $"{count} point";
}
