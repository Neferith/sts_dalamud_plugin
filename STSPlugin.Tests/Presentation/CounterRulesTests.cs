using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des limites d'un compteur.</summary>
public sealed class CounterRulesTests
{
    /// <summary>Vérifie qu'une valeur intermédiaire peut être diminuée.</summary>
    [Fact]
    public void CanDecrement_ValeurIntermediaire_RetourneTrue()
    {
        CounterRules.CanDecrement(0, -3).Should().BeTrue();
    }

    /// <summary>Vérifie que le minimum bloque la diminution.</summary>
    [Fact]
    public void CanDecrement_RespecteLeMinimum()
    {
        CounterRules.CanDecrement(-3, -3).Should().BeFalse();
        CounterRules.CanDecrement(-4, -3).Should().BeFalse();
    }

    /// <summary>Vérifie qu'une valeur intermédiaire peut être augmentée et que le maximum la bloque.</summary>
    [Fact]
    public void CanIncrement_RespecteLeMaximum()
    {
        CounterRules.CanIncrement(0, 3).Should().BeTrue();
        CounterRules.CanIncrement(3, 3).Should().BeFalse();
        CounterRules.CanIncrement(4, 3).Should().BeFalse();
    }

    /// <summary>Vérifie que la valeur est bornée inférieurement, conservée ou bornée supérieurement.</summary>
    [Fact]
    public void Clamp_BorneLaValeurDansLesLimites()
    {
        CounterRules.Clamp(-4, -3, 3).Should().Be(-3);
        CounterRules.Clamp(0, -3, 3).Should().Be(0);
        CounterRules.Clamp(4, -3, 3).Should().Be(3);
    }
}
