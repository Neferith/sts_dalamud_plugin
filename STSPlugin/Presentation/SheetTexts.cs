using System.Collections.Generic;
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
            var label = certification.FreePoints == 1 ? "point offert" : "points offerts";
            grants.Add($"{certification.FreePoints} {label} : {abilities.GetById(abilityId)?.Name ?? abilityId}");
        }

        return string.Join(", ", grants);
    }

    /// <summary>Écrit un nombre de points dépensés.</summary>
    /// <param name="points">Nombre de points.</param>
    /// <returns>« 1 dépensé » ou « 8 dépensés ».</returns>
    public static string SpentPoints(int points) => points > 1 ? $"{points} dépensés" : $"{points} dépensé";
}
