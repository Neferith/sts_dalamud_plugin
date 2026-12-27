using FluentAssertions;
using Sts.Domain;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests des limites d'usage.</summary>
public class UsageLimitsTests
{
    /// <summary>Chaque limite donne son nombre d'utilisations, sa période et son texte.</summary>
    [Theory]
    [InlineData("OncePerCombat", 1, true, "1 fois par combat")]
    [InlineData("TwicePerCombat", 2, true, "2 fois par combat")]
    [InlineData("OncePerEvent", 1, false, "1 fois par event")]
    [InlineData("TwicePerEvent", 2, false, "2 fois par event")]
    [InlineData("ThreeTimesPerEvent", 3, false, "3 fois par event")]
    public void Limite_NombrePeriodeEtTexte(string name, int uses, bool perCombat, string text)
    {
        var limit = UsageLimits.Parse(name);

        limit.MaxUses().Should().Be(uses);
        limit.IsPerCombat().Should().Be(perCombat);
        limit.Label().Should().Be(text);
    }

    /// <summary>Sans limite, ou avec un nom inconnu, il n'y a rien à compter.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("None")]
    [InlineData("Parfois")]
    public void Limite_Absente(string? name)
    {
        UsageLimits.Parse(name).Should().Be(UsageLimit.None);
        UsageLimit.None.MaxUses().Should().Be(0);
        UsageLimit.None.Label().Should().BeEmpty();
    }

    /// <summary>Un niveau peut changer la limite. Elle vaut aussi pour les niveaux suivants.</summary>
    [Fact]
    public void LimitAt_DernierNiveauQuiLaChange()
    {
        var ability = new Ability("corne", "Corne", AbilityCategory.Job,
            [new(1, ""), new(2, "", UsageLimit.TwicePerEvent), new(3, "")], UsageLimit: UsageLimit.OncePerEvent);

        ability.LimitAt(1).Should().Be(UsageLimit.OncePerEvent);
        ability.LimitAt(2).Should().Be(UsageLimit.TwicePerEvent);
        ability.LimitAt(3).Should().Be(UsageLimit.TwicePerEvent);
    }
}
