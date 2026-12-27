using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests des effets qui dépendent d'une caractéristique choisie au début de l'event.</summary>
public class EventConditionsTests
{
    private static readonly ActionCatalog Catalog = new(
        [
            new("milieu", "Milieu", [new("foret", "Forêt"), new("mer", "Mer")], PerEvent: true),
            new("distance", "Distance", [new("contact", "Contact")]),
        ],
        [new("attaque", "Attaque", [new("distance")], [])]);

    /// <summary>Le bonus d'un milieu devient permanent dans ce milieu, et disparaît ailleurs.</summary>
    [Theory]
    [InlineData("foret", 3)]
    [InlineData("mer", 2)]
    [InlineData(null, 2)]
    public void Apply_RerollDUnMilieu(string? environment, int expectedRerolls)
    {
        var trait = WithEffect(new(TraitEffectType.BonusRerolls, 1, When: Condition(null, ("milieu", "foret"))));

        var traits = Apply(trait, environment);

        RerollRules.Total(Rank.Get(RankKey.Veteran), traits).Should().Be(expectedRerolls);
    }

    /// <summary>Le reste de la condition est gardé.</summary>
    [Fact]
    public void Apply_ConditionMixte_GardeLeJetVise()
    {
        var trait = WithEffect(new(TraitEffectType.BonusSuccess, 1,
            When: Condition("attaque", ("milieu", "foret"), ("distance", "contact"))));

        var effect = Apply(trait, "foret").Single().Effects!.Single();

        effect.When.Should().BeEquivalentTo(Condition("attaque", ("distance", "contact")));
        Apply(trait, "mer").Single().Effects.Should().BeEmpty();
    }

    /// <summary>« Sauf en forêt » : sans effet en forêt, sans restriction ailleurs.</summary>
    [Fact]
    public void Apply_ExceptionSurLeMilieu()
    {
        var trait = WithEffect(new(TraitEffectType.BonusSuccess, 1, Unless: Condition(null, ("milieu", "foret"))));

        Apply(trait, "foret").Single().Effects.Should().BeEmpty();
        Apply(trait, "mer").Single().Effects!.Single().IsPermanent.Should().BeTrue();
        Apply(trait, null).Single().Effects!.Single().IsPermanent.Should().BeTrue();
    }

    /// <summary>« Sauf une attaque en forêt » : seule l'attaque est exclue, et en forêt seulement.</summary>
    [Fact]
    public void Apply_ExceptionMixte_GardeLeJetExclu()
    {
        var trait = WithEffect(new(TraitEffectType.BonusSuccess, 1, Unless: Condition("attaque", ("milieu", "foret"))));

        Apply(trait, "foret").Single().Effects!.Single().Unless.Should().BeEquivalentTo(Condition("attaque"));
        Apply(trait, "mer").Single().Effects!.Single().Unless.Should().BeNull();
    }

    /// <summary>Un trait qui ne dépend pas de l'event ne change pas.</summary>
    [Fact]
    public void Apply_SansCaracteristiqueDEvent_NeChangeRien()
    {
        var traits = new[]
        {
            WithEffect(new(TraitEffectType.BonusSuccess, 1, When: Condition("attaque", ("distance", "contact")))),
            WithEffect(new(TraitEffectType.BonusRerolls, 1, Context: "combat")),
            new Trait("vide", "Vide", "", TraitCategory.Job),
        };

        EventConditions.Apply(traits, Catalog, Values(("milieu", "foret"))).Should().Equal(traits);
    }

    /// <summary>La condition d'un trait peut demander un milieu en plus d'un type qui ne l'utilise pas.</summary>
    [Fact]
    public void FindProblem_AccepteLeMilieuAvecUnType()
    {
        Catalog.FindProblem("attaque", Values(("milieu", "mer"))).Should().BeNull();
        Catalog.FindProblem("attaque", Values(("milieu", "lune"))).Should().Be("« Milieu » n'a pas de valeur « lune »");
        Catalog.EventCharacteristics.Select(item => item.Id).Should().Equal("milieu");
    }

    private static Trait WithEffect(TraitEffect effect)
        => new("trait", "Trait", "", TraitCategory.Origine, Effects: [effect]);

    private static IReadOnlyList<Trait> Apply(Trait trait, string? environment)
        => EventConditions.Apply([trait], Catalog, environment is null ? Values() : Values(("milieu", environment)));
}
