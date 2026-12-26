using System.Linq;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des traits et compétences proposés.</summary>
public sealed class SheetCatalogTests
{
    /// <summary>Les traits d'origine, d'un autre job ou déjà équipés sont absents.</summary>
    [Fact]
    public void AvailableTraits_SansOrigineNiAutreJobNiEquipe()
    {
        Traits(new Character { JobId = "machiniste" }).Should().Equal("polyvalence", "pistolero");
        Traits(new Character { JobId = "tank" }).Should().Equal("polyvalence", "rempart");
        Traits(new Character()).Should().Equal("polyvalence");
        Traits(new Character { JobId = "machiniste", EquippedTraitIds = ["polyvalence"] }).Should().Equal("pistolero");
    }

    /// <summary>La catégorie et la recherche se combinent.</summary>
    [Fact]
    public void AvailableTraits_FiltreParCategorieEtRecherche()
    {
        var character = new Character { JobId = "machiniste" };

        Traits(character, TraitCategory.Job).Should().Equal("pistolero");
        Traits(character, query: "SUPPLEMENTAIRE").Should().Equal("polyvalence");
        Traits(character, TraitCategory.Job, "supplémentaire").Should().BeEmpty();
    }

    /// <summary>Les compétences apprises ou d'un autre job sont absentes, armes d'abord.</summary>
    [Fact]
    public void AvailableAbilities_SansApprisesNiAutreJob()
    {
        Abilities(new Character { JobId = "machiniste" }).Should().Equal("arme_a_feu", "souffle");
        Abilities(new Character { JobId = "tank" }).Should().Equal("arme_a_feu", "souffle", "bouclier");
        Abilities(new Character { EquippedAbilities = [new() { AbilityId = "arme_a_feu", Level = 1 }] })
            .Should().Equal("souffle");
    }

    /// <summary>La recherche porte aussi sur les descriptions de tous les niveaux.</summary>
    [Fact]
    public void AvailableAbilities_FiltreParCategorieEtRecherche()
    {
        var character = new Character { JobId = "tank" };

        Abilities(character, AbilityCategory.Weapon).Should().Equal("arme_a_feu");
        Abilities(character, query: "tres bien").Should().Equal("arme_a_feu");
        Abilities(character, AbilityCategory.Job, "tres bien").Should().BeEmpty();
    }

    /// <summary>Les traits d'origine certifiés passent devant et le disent.</summary>
    [Fact]
    public void OriginTraits_CertifiesDAbord()
    {
        var noble = new Trait("noble", "Noble", "", TraitCategory.Origine);
        var pauvre = new Trait("pauvre", "Pauvre", "", TraitCategory.Origine);
        var character = new Character
        {
            Certifications = [new Certification { LinkedOriginTraitId = "pauvre" }],
        };

        SheetCatalog.OriginTraits(character, SheetFakes.TraitsWith(noble, pauvre))
            .Select(option => option.Label).Should().Equal("Pauvre (certifié)", "Noble");
    }

    private static string[] Traits(Character character, TraitCategory? category = null, string query = "")
        => SheetCatalog.AvailableTraits(character, SheetFakes.Traits, category, query)
            .Select(trait => trait.Id).ToArray();

    private static string[] Abilities(Character character, AbilityCategory? category = null, string query = "")
        => SheetCatalog.AvailableAbilities(character, SheetFakes.Abilities, category, query)
            .Select(ability => ability.Id).ToArray();
}
