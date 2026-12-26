using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.Presentation;

/// <summary>Repère les traits et compétences réservés à un autre job. Rien n'est jamais retiré.</summary>
public static class JobCompatibility
{
    /// <summary>Indique si un élément est réservé à d'autres jobs.</summary>
    /// <param name="requiredJobIds">Jobs autorisés, ou null si tous le sont.</param>
    /// <param name="jobId">Job du personnage, ou null.</param>
    /// <returns>Vrai si le job n'est pas autorisé.</returns>
    public static bool IsReservedToOthers(IReadOnlyList<string>? requiredJobIds, string? jobId)
        => requiredJobIds is { Count: > 0 } && (jobId is null || !requiredJobIds.Contains(jobId));

    /// <summary>Indique si une compétence est réservée à d'autres jobs. Une arme ne l'est jamais.</summary>
    /// <param name="ability">Compétence.</param>
    /// <param name="jobId">Job du personnage, ou null.</param>
    /// <returns>Vrai si le job n'est pas autorisé.</returns>
    public static bool IsAbilityReservedToOthers(Ability ability, string? jobId)
        => ability.Category != AbilityCategory.Weapon && IsReservedToOthers(ability.RequiredJobIds, jobId);

    /// <summary>Nomme les jobs auxquels un élément est réservé.</summary>
    /// <param name="requiredJobIds">Jobs autorisés.</param>
    /// <param name="jobs">Jobs des règles.</param>
    /// <returns>« Réservé à Machiniste, Sage ».</returns>
    public static string ReservedLabel(IReadOnlyList<string>? requiredJobIds, JobRepository jobs)
        => "Réservé à " + string.Join(", ", (requiredJobIds ?? []).Select(id => jobs.GetById(id)?.Name ?? id));

    /// <summary>Avertit des éléments équipés réservés à un autre job.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <param name="jobId">Job choisi, ou null.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <param name="abilities">Compétences des règles.</param>
    /// <returns>L'avertissement, ou null si tout convient.</returns>
    public static string? Describe(
        Character character, string? jobId, TraitRepository traits, AbilityRepository abilities)
    {
        var count = character.EquippedTraitIds.Count(id => IsReservedToOthers(traits.GetById(id)?.RequiredJobIds, jobId))
            + character.EquippedAbilities.Count(
                equipped => abilities.GetById(equipped.AbilityId) is { } ability && IsAbilityReservedToOthers(ability, jobId));
        return count switch
        {
            0 => null,
            1 => "1 trait ou compétence est réservé à un autre job. Il reste équipé.",
            _ => $"{count} traits ou compétences sont réservés à un autre job. Ils restent équipés.",
        };
    }
}
