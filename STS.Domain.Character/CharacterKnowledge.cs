using System.Collections.Generic;
using System.Linq;
using Sts.Domain.Repository;

namespace Sts.Domain.Character;

/// <summary>Trie ce que les certifications donnent à une fiche. Plugin, site et exports montrent les mêmes listes.</summary>
public static class CharacterKnowledge
{
    /// <summary>Donne les connaissances certifiées, sous le nom de leur certification (ex : « Histoire (Eorzea) »).</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <returns>Les noms, sans doublon.</returns>
    public static IReadOnlyList<string> GetKnowledge(this Character character, TraitRepository traits)
        => character.Certifications
            .Where(certification => IsKnowledge(certification.LinkedOriginTraitId, traits))
            .Select(certification => certification.Name)
            .Distinct()
            .ToList();

    /// <summary>Donne les passifs à montrer un par un : tous, sauf les connaissances.</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <returns>Identifiants des traits, sans doublon.</returns>
    public static IReadOnlyList<string> GetPassives(this Character character, TraitRepository traits)
        => character.GetPassiveTraitIds().Where(id => !IsKnowledge(id, traits)).ToList();

    /// <summary>Donne les certifications qui ne sont pas des connaissances.</summary>
    /// <param name="character">Fiche.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <returns>Les certifications, dans l'ordre de la fiche.</returns>
    public static IReadOnlyList<Certification> GetOtherCertifications(this Character character, TraitRepository traits)
        => character.Certifications
            .Where(certification => !IsKnowledge(certification.LinkedOriginTraitId, traits))
            .ToList();

    private static bool IsKnowledge(string? traitId, TraitRepository traits)
        => traitId is not null && traits.GetById(traitId)?.Category == TraitCategory.Connaissance;
}
