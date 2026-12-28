using FluentAssertions;
using Sts.Domain;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests des jets qu'une action peut décrire, et de ce qu'il reste à demander au joueur.</summary>
public class PossibleRollsTests
{
    private static readonly ActionCatalog Catalog = new(
        [
            new("type_attaque", "Type d'attaque",
                [new("melee", "Mêlée"), new("a_distance", "À distance"), new("magique", "Magique")]),
            new("surprise", "Surprise", [new("non", "Normale"), new("oui", "Par surprise")]),
            new("vide", "Vide", []),
        ],
        [
            new("attaque", "Attaque", [new("type_attaque"), new("surprise", "non")], [ActionRequirementType.Weapon]),
            new("defense", "Défense", [new("type_attaque")], []),
            new("discretion", "Discrétion", [], []),
            new("priere", "Prière", [new("vide")], []),
        ]);

    /// <summary>Une caractéristique sans valeur donne un jet par valeur ; une valeur par défaut n'est pas demandée.</summary>
    [Fact]
    public void PossibleRolls_ValeurAbsente_UnJetParValeur()
    {
        var rolls = Catalog.PossibleRolls(Action(Roll("attaque")));

        rolls.Select(roll => roll.Values["type_attaque"]).Should().Equal("melee", "a_distance", "magique");
        rolls.Should().BeEquivalentTo(
        [
            Roll("attaque", ("type_attaque", "melee"), ("surprise", "non")),
            Roll("attaque", ("type_attaque", "a_distance"), ("surprise", "non")),
            Roll("attaque", ("type_attaque", "magique"), ("surprise", "non")),
        ]);
    }

    /// <summary>Une action précise, ou sans caractéristique, ne donne qu'un jet.</summary>
    [Fact]
    public void PossibleRolls_RienNeManque_UnSeulJet()
    {
        Catalog.PossibleRolls(Action(Roll("attaque", ("type_attaque", "melee"), ("surprise", "oui"))))
            .Should().BeEquivalentTo([Roll("attaque", ("type_attaque", "melee"), ("surprise", "oui"))]);
        Catalog.PossibleRolls(Action(Roll("discretion"))).Should().BeEquivalentTo([Roll("discretion")]);
    }

    /// <summary>Un type supprimé des données ou une caractéristique sans valeur n'empêche pas de lancer.</summary>
    [Theory]
    [InlineData("danse")]
    [InlineData("priere")]
    public void PossibleRolls_RienAProposer_UnSeulJet(string typeId)
        => Catalog.PossibleRolls(Action(Roll(typeId))).Should().BeEquivalentTo([Roll(typeId)]);

    /// <summary>Une action de la 25.5 ne propose que ce qu'elle visait.</summary>
    [Fact]
    public void PossibleRolls_ActionAncienne_SeulementSesValeurs()
    {
        Catalog.PossibleRolls(new RollAction { Contexts = ["attaque", "attaque_melee"] })
            .Should().BeEquivalentTo([Roll("attaque", ("type_attaque", "melee"), ("surprise", "non"))]);
        Catalog.PossibleRolls(new RollAction { Contexts = ["attaque_melee", "attaque_magique"] })
            .Select(roll => roll.Values["type_attaque"]).Should().BeEquivalentTo("melee", "magique");
        Catalog.PossibleRolls(new RollAction { Contexts = ["defense", "discretion"] })
            .Select(roll => roll.TypeId).Should().Equal("defense", "defense", "defense", "discretion");
        Catalog.PossibleRolls(new RollAction { Contexts = ["primordial"] }).Should().BeEmpty();
    }

    /// <summary>L'action précisée garde son identité, et prend les prérequis de son type.</summary>
    [Fact]
    public void Specify_GardeLActionEtAjouteLesPrerequis()
    {
        var action = new RollAction { Id = "tir", Name = "Tir", Contexts = ["attaque", "primordial"], IsPredefined = true };
        var details = Roll("attaque", ("type_attaque", "a_distance"));

        var specified = Catalog.Specify(action, details);

        specified.Should().NotBeSameAs(action);
        specified.Should().BeEquivalentTo(new RollAction
        {
            Id = "tir", Name = "Tir", Contexts = ["attaque", "primordial"], IsPredefined = true,
            Details = details, Requirements = [ActionRequirementType.Weapon],
        });
        action.Details.Should().BeNull();
        action.Requirements.Should().BeEmpty();
        Catalog.Specify(specified, details).Requirements.Should().Equal(ActionRequirementType.Weapon);
    }

    /// <summary>La description nomme le type et les valeurs, sans répéter celles par défaut.</summary>
    [Fact]
    public void Describe_NommeCeQuiEstPrecise()
    {
        Catalog.Describe(Roll("attaque", ("type_attaque", "a_distance"), ("surprise", "non")))
            .Should().Be("Attaque · À distance");
        Catalog.Describe(Roll("attaque", ("surprise", "oui"))).Should().Be("Attaque · Par surprise");
        Catalog.Describe(Roll("danse", ("lune", "pleine"))).Should().Be("danse");
    }

    private static RollAction Action(ActionDetails details) => new() { Id = "action", Name = "Action", Details = details };
}
