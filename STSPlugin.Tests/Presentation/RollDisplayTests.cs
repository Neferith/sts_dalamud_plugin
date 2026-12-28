using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des textes communs aux jets.</summary>
public sealed class RollDisplayTests
{
    /// <summary>Vérifie le nom d'un jet avec et sans action.</summary>
    [Theory]
    [InlineData("Défense", "Défense")]
    [InlineData(null, "Jet libre")]
    public void ActionName_AvecOuSansAction_NommeLeJet(string? action, string expected)
        => RollDisplay.ActionName(action).Should().Be(expected);

    /// <summary>Vérifie l'accord du nombre de réussites.</summary>
    [Theory]
    [InlineData(0, "Aucune réussite")]
    [InlineData(1, "1 réussite")]
    [InlineData(2, "2 réussites")]
    [InlineData(4, "4 réussites")]
    public void SuccessLabel_AccordeLeNombre(int successes, string expected)
        => RollDisplay.SuccessLabel(successes).Should().Be(expected);

    /// <summary>Vérifie la couleur selon le nombre de réussites.</summary>
    [Theory]
    [InlineData(0, TextTone.Error)]
    [InlineData(1, TextTone.Normal)]
    [InlineData(2, TextTone.Success)]
    [InlineData(5, TextTone.Success)]
    public void SuccessTone_SuitLeNombre(int successes, TextTone expected)
        => RollDisplay.SuccessTone(successes).Should().Be(expected);

    /// <summary>Vérifie le signe affiché devant un nombre.</summary>
    [Theory]
    [InlineData(2, "+2")]
    [InlineData(0, "0")]
    [InlineData(-3, "-3")]
    public void Signed_AjouteLeSigne(int value, string expected)
        => RollDisplay.Signed(value).Should().Be(expected);

    /// <summary>Vérifie l'aide du modificateur, nul puis dans les deux sens.</summary>
    [Theory]
    [InlineData(0, 5, 5, "de -3 à +3")]
    [InlineData(1, 5, 4, "Palier 4+ au lieu de 5+")]
    [InlineData(-2, 6, 8, "Palier 8+ au lieu de 6+")]
    public void ModifierHint_ExpliqueLEffetSurLePalier(int modifier, int rankPalier, int basePalier, string expected)
        => RollDisplay.ModifierHint(modifier, rankPalier, basePalier).Should().Be(expected);
}
