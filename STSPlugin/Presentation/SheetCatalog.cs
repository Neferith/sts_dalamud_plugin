using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.Presentation;

/// <summary>Traits et compétences proposés à un personnage.</summary>
public static class SheetCatalog
{
    /// <summary>Catégories de traits, dans l'ordre d'affichage. Null les accepte toutes.</summary>
    public static IReadOnlyList<(TraitCategory? Value, string Label)> TraitCategories { get; } =
    [
        (null, "Toutes"),
        (TraitCategory.Connaissance, "Connaissances"),
        (TraitCategory.RoleDps, "Rôle — DPS"),
        (TraitCategory.RoleSoigneur, "Rôle — Soigneur"),
        (TraitCategory.RoleTank, "Rôle — Tank"),
        (TraitCategory.Job, "Job"),
    ];

    /// <summary>Catégories de compétences, dans l'ordre d'affichage. Null les accepte toutes.</summary>
    public static IReadOnlyList<(AbilityCategory? Value, string Label)> AbilityCategories { get; } =
    [
        (null, "Toutes"),
        (AbilityCategory.Weapon, "Armes"),
        (AbilityCategory.RoleDps, "Rôle — DPS"),
        (AbilityCategory.RoleSoigneur, "Rôle — Soigneur"),
        (AbilityCategory.RoleTank, "Rôle — Tank"),
        (AbilityCategory.Job, "Job"),
    ];

    /// <summary>Donne les traits à ajouter : ni équipés, ni d'origine, ni réservés à un autre job.</summary>
    /// <param name="character">Personnage.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <param name="category">Catégorie voulue, ou null pour toutes.</param>
    /// <param name="query">Recherche sur le nom et la description.</param>
    /// <returns>Les traits, dans l'ordre des catégories.</returns>
    public static IReadOnlyList<Trait> AvailableTraits(
        Character character, TraitRepository traits, TraitCategory? category, string query)
        => traits.GetAll()
            .Where(trait => trait.Category != TraitCategory.Origine && (category is null || trait.Category == category))
            .Where(trait => !character.HasTrait(trait.Id))
            .Where(trait => !JobCompatibility.IsReservedToOthers(trait.RequiredJobIds, character.JobId))
            .Where(trait => TextSearch.Matches(query, trait.Name, trait.Description))
            .OrderBy(trait => trait.Category)
            .ToList();

    /// <summary>Donne les compétences à apprendre : ni apprises, ni réservées à un autre job.</summary>
    /// <param name="character">Personnage.</param>
    /// <param name="abilities">Compétences des règles.</param>
    /// <param name="category">Catégorie voulue, ou null pour toutes.</param>
    /// <param name="query">Recherche sur le nom et les descriptions.</param>
    /// <returns>Les compétences, dans l'ordre des catégories.</returns>
    public static IReadOnlyList<Ability> AvailableAbilities(
        Character character, AbilityRepository abilities, AbilityCategory? category, string query)
        => abilities.GetAll()
            .Where(ability => category is null || ability.Category == category)
            .Where(ability => character.GetAbilityLevel(ability.Id) == 0)
            .Where(ability => !JobCompatibility.IsAbilityReservedToOthers(ability, character.JobId))
            .Where(ability => TextSearch.Matches(
                query, [ability.Name, .. ability.Levels.Select(level => level.Description)]))
            .OrderBy(ability => ability.Category)
            .ToList();

    /// <summary>Donne les traits d'origine, certifiés d'abord.</summary>
    /// <param name="character">Personnage.</param>
    /// <param name="traits">Traits des règles.</param>
    /// <returns>Les traits et leurs libellés.</returns>
    public static IReadOnlyList<(Trait Trait, string Label)> OriginTraits(Character character, TraitRepository traits)
        => traits.GetByCategory(TraitCategory.Origine)
            .Select(trait => (Trait: trait, IsCertified: character.HasCertificationForOriginTrait(trait.Id)))
            .OrderByDescending(option => option.IsCertified)
            .Select(option => (option.Trait, option.IsCertified ? $"{option.Trait.Name} (certifié)" : option.Trait.Name))
            .ToList();
}
