using FluentAssertions;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests des conditions qui choisissent les jets touchés par un effet.</summary>
public class ActionConditionTests
{
    /// <summary>Sans critère, tout jet convient.</summary>
    [Fact]
    public void Matches_SansCritere_AccepteTout()
        => Condition(null).Matches(Roll("attaque", ("distance", "contact"))).Should().BeTrue();

    /// <summary>Le type et chaque valeur sont comparés à ceux du jet.</summary>
    [Theory]
    [InlineData("attaque", "distance", "a_distance", true)]
    [InlineData("defense", "distance", "a_distance", false)]
    [InlineData(null, "distance", "a_distance", true)]
    [InlineData("attaque", "distance", "contact", false)]
    [InlineData("attaque", "degats", "physique", true)]
    public void Matches_CompareLeTypeEtLaValeur(string? typeId, string characteristic, string value, bool expected)
        => Condition(typeId, (characteristic, value))
            .Matches(Roll("attaque", ("distance", "a_distance"), ("degats", "physique"))).Should().Be(expected);

    /// <summary>Toutes les valeurs demandées doivent être remplies.</summary>
    [Fact]
    public void Matches_UneValeurSurDeuxRemplie_Refuse()
        => Condition("attaque", ("distance", "a_distance"), ("degats", "magique"))
            .Matches(Roll("attaque", ("distance", "a_distance"), ("degats", "physique"))).Should().BeFalse();

    /// <summary>Une valeur que le jet ne précise pas ne remplit pas le critère qui la demande.</summary>
    [Fact]
    public void Matches_ValeurNonPrecisee_Refuse()
        => Condition("attaque", ("distance", "contact")).Matches(Roll("attaque")).Should().BeFalse();

    /// <summary>Un type inventé dans l'admin fonctionne sans rien ajouter au code.</summary>
    [Fact]
    public void Matches_TypeInvente_Fonctionne()
        => Condition("cuisine", ("plat", "dessert")).Matches(Roll("cuisine", ("plat", "dessert"))).Should().BeTrue();
}
