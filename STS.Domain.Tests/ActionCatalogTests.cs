using FluentAssertions;
using Sts.Domain;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests des types d'action et des caractéristiques déclarés dans les données.</summary>
public class ActionCatalogTests
{
    private static readonly ActionCatalog Catalog = new(
        [
            new("distance", "Distance", [new("contact", "Contact"), new("a_distance", "À distance")]),
            new("surprise", "Surprise", [new("oui", "Oui"), new("non", "Non")]),
        ],
        [
            new("attaque", "Attaque", [new("distance"), new("surprise", "non")], [ActionRequirementType.Weapon]),
            new("discretion", "Discrétion", [], []),
        ]);

    /// <summary>Un jet conforme n'a pas de problème, même si une valeur reste à demander.</summary>
    [Fact]
    public void FindProblem_Conforme_Aucun()
    {
        Catalog.FindProblem("attaque", Values(("distance", "contact"), ("surprise", "oui"))).Should().BeNull();
        Catalog.FindProblem("attaque", Values()).Should().BeNull();
        Catalog.FindProblem(null, Values(("distance", "contact"))).Should().BeNull();
    }

    /// <summary>Le motif nomme ce qui ne va pas.</summary>
    [Theory]
    [InlineData("danse", "distance", "contact", "type inconnu « danse »")]
    [InlineData("attaque", "creature", "neant", "caractéristique inconnue « creature »")]
    [InlineData(null, "creature", "neant", "caractéristique inconnue « creature »")]
    [InlineData("attaque", "distance", "lune", "« Distance » n'a pas de valeur « lune »")]
    [InlineData("discretion", "distance", "contact", "« Discrétion » n'a pas de caractéristique « Distance »")]
    public void FindProblem_NonConforme_DonneLeMotif(string? typeId, string characteristic, string value, string expected)
        => Catalog.FindProblem(typeId, Values((characteristic, value))).Should().Be(expected);

    /// <summary>Une valeur par défaut remplit ce que le jet ne précise pas. Les autres restent à demander.</summary>
    [Fact]
    public void Complete_AjouteLesValeursParDefaut()
        => Catalog.Complete(Roll("attaque")).Should().BeEquivalentTo(Roll("attaque", ("surprise", "non")));

    /// <summary>Une valeur choisie n'est pas remplacée par celle par défaut.</summary>
    [Fact]
    public void Complete_GardeLesValeursChoisies()
        => Catalog.Complete(Roll("attaque", ("surprise", "oui")))
            .Should().BeEquivalentTo(Roll("attaque", ("surprise", "oui")));

    /// <summary>Un type inconnu ne se complète pas.</summary>
    [Fact]
    public void Complete_TypeInconnu_Inchange()
        => Catalog.Complete(Roll("danse")).Should().BeEquivalentTo(Roll("danse"));
}
