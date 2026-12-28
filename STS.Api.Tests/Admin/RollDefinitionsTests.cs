using FluentAssertions;
using Sts.Admin.Models;
using Sts.Domain.DataSource;
using Xunit;

namespace Sts.Api.Tests.Admin;

/// <summary>Tests des choix proposés par l'admin pour décrire un jet.</summary>
public class RollDefinitionsTests
{
    private static readonly RollDefinitions Definitions = AdminTestData.Definitions;

    /// <summary>Un type ne propose que ses caractéristiques, dans l'ordre où il les déclare.</summary>
    [Fact]
    public void CharacteristicsOf_Type_SeulementLesSiennes()
    {
        Definitions.CharacteristicsOf("attaque").Select(item => item.Id).Should().Equal("degats", "distance");
        Definitions.CharacteristicsOf("discretion").Should().BeEmpty();
        Definitions.CharacteristicsOf("inconnu").Should().BeEmpty();
    }

    /// <summary>Sans type, une condition peut porter sur n'importe quelle caractéristique.</summary>
    [Fact]
    public void CharacteristicsOf_SansType_Toutes()
        => Definitions.CharacteristicsOf(null).Should().HaveCount(3);

    /// <summary>Un effet peut viser un milieu avec n'importe quel type ; une action, jamais.</summary>
    [Fact]
    public void CriteriaOf_AjouteLesCaracteristiquesDEvent()
    {
        var definitions = Definitions with
        {
            Characteristics = [new() { Id = "milieu", Name = "Milieu", PerEvent = true }, .. Definitions.Characteristics],
        };

        definitions.CriteriaOf("attaque").Select(item => item.Id).Should().Equal("degats", "distance", "milieu");
        definitions.CriteriaOf(null).Select(item => item.Id).Should().Equal("distance", "degats", "sujet", "milieu");
        definitions.CharacteristicsOf("attaque").Select(item => item.Id).Should().Equal("degats", "distance");

        var criteria = Criteria("attaque", ("milieu", "mer"), ("degats", "magique"));
        definitions.ChangeType(criteria, "discretion");
        criteria.Should().BeEquivalentTo(Criteria("discretion", ("milieu", "mer")));
    }

    /// <summary>Changer de type garde les valeurs qui existent encore et retire les autres.</summary>
    [Fact]
    public void ChangeType_RetireLesValeursQuiNExistentPlus()
    {
        var criteria = Criteria("attaque", ("distance", "contact"), ("degats", "magique"));

        Definitions.ChangeType(criteria, "defense");

        criteria.Should().BeEquivalentTo(Criteria("defense", ("distance", "contact")));
    }

    /// <summary>Revenir à « n'importe quelle action » ne retire rien.</summary>
    [Fact]
    public void ChangeType_VersAucun_GardeLesValeurs()
    {
        var criteria = Criteria("attaque", ("distance", "contact"));

        Definitions.ChangeType(criteria, "");

        criteria.Should().BeEquivalentTo(Criteria(null, ("distance", "contact")));
    }

    /// <summary>Un choix vide retire la valeur : elle est à demander, ou elle accepte tout.</summary>
    [Fact]
    public void SetValue_PoseRemplaceEtRetire()
    {
        var criteria = new ActionDetailsData { Type = "attaque" };

        RollDefinitions.SetValue(criteria, "distance", "contact");
        RollDefinitions.SetValue(criteria, "distance", "a_distance");
        RollDefinitions.SetValue(criteria, "degats", "magique");
        RollDefinitions.SetValue(criteria, "degats", "");

        criteria.Should().BeEquivalentTo(Criteria("attaque", ("distance", "a_distance")));
    }

    /// <summary>La description emploie les noms affichés, et l'identifiant si l'élément n'existe plus.</summary>
    [Fact]
    public void Describe_EmploieLesNoms()
    {
        Definitions.Describe(Criteria("attaque", ("distance", "a_distance"), ("degats", "magique")))
            .Should().Be("Attaque · À distance · Magique");
        Definitions.Describe(Criteria("discretion")).Should().Be("Discrétion");
        Definitions.Describe(Criteria(null, ("distance", "contact"))).Should().Be("Contact");
        Definitions.Describe(new ActionDetailsData()).Should().Be("n'importe quelle action");
        Definitions.Describe(Criteria("danse", ("distance", "lune"))).Should().Be("danse · lune");
    }

    /// <summary>La cible d'un effet se lit d'un coup d'œil dans la liste des traits.</summary>
    [Fact]
    public void DescribeTarget_DitCeQueLEffetTouche()
    {
        Definitions.DescribeTarget(new()).Should().Be("tous les jets");
        Definitions.DescribeTarget(new() { Context = "primordial" }).Should().Be("ancien contexte « primordial »");
        Definitions.DescribeTarget(new() { Unless = Criteria("discretion") }).Should().Be("tous les jets, sauf Discrétion");
        Definitions.DescribeTarget(new()
        {
            When = Criteria("attaque"),
            Unless = Criteria("attaque", ("distance", "contact")),
        }).Should().Be("Attaque, sauf Attaque · Contact");
    }

    private static ActionDetailsData Criteria(string? type, params (string Characteristic, string Value)[] values)
        => new() { Type = type, Values = values.ToDictionary(value => value.Characteristic, value => value.Value) };
}
