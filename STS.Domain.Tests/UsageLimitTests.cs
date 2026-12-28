using FluentAssertions;
using Sts.Domain;
using Sts.Domain.DataSource;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests des limites d'usage.</summary>
public class UsageLimitTests
{
    /// <summary>N'importe quel nombre se lit et s'écrit, par combat ou par event.</summary>
    [Theory]
    [InlineData(1, "Combat", "1 fois par combat", "1× par combat")]
    [InlineData(3, "Combat", "3 fois par combat", "3× par combat")]
    [InlineData(12, "Event", "12 fois par event", "12× par event")]
    public void Read_NombreEtPeriode(int count, string per, string label, string shortLabel)
    {
        var limit = UsageLimit.Read(new() { Count = count, Per = per })!;

        limit.Count.Should().Be(count);
        limit.Label.Should().Be(label);
        limit.ShortLabel.Should().Be(shortLabel);
    }

    /// <summary>Absente ou illisible, il n'y a rien à compter.</summary>
    [Fact]
    public void Read_AbsenteOuIllisible_Null()
    {
        UsageLimit.Read(null).Should().BeNull();
        UsageLimit.Read(new() { Count = 0, Per = "Combat" }).Should().BeNull();
        UsageLimit.Read(new() { Count = 1, Per = "Saison" }).Should().BeNull();
        UsageLimit.Read(new() { Count = 1, Per = "0" }).Should().BeNull("un nombre n'est pas un nom");
    }

    /// <summary>Un niveau peut changer la limite. Elle vaut aussi pour les niveaux suivants.</summary>
    [Fact]
    public void LimitAt_DernierNiveauQuiLaChange()
    {
        UsageLimit once = new(1, UsagePeriod.Event), twice = new(2, UsagePeriod.Event);
        var ability = new Ability("corne", "Corne", AbilityCategory.Job,
            [new(1, ""), new(2, "", twice), new(3, "")], UsageLimit: once);

        ability.LimitAt(1).Should().Be(once);
        ability.LimitAt(2).Should().Be(twice);
        ability.LimitAt(3).Should().Be(twice);
    }
}
