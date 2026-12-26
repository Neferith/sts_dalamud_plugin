using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de la recherche de traits et de compétences.</summary>
public sealed class TextSearchTests
{
    /// <summary>Vérifie la casse, les accents, les ligatures et les recherches vides.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("spécialiste", true)]
    [InlineData("SPECIALISTE", true)]
    [InlineData(" distance ", true)]
    [InlineData("reussite", true)]
    [InlineData("coeur", true)]
    [InlineData("cœur", true)]
    [InlineData("d'attaque", true)]
    [InlineData("soigneur", false)]
    public void Matches_IgnoreCasseEtAccents(string query, bool expected)
        => TextSearch.Matches(query, "Spécialiste à distance", "+1 Réussite aux jets d’attaque du cœur.")
            .Should().Be(expected);

    /// <summary>Un texte absent ne correspond qu'à une recherche vide.</summary>
    [Fact]
    public void Matches_TexteAbsent()
    {
        TextSearch.Matches("a", null, "").Should().BeFalse();
        TextSearch.Matches("", (string?)null).Should().BeTrue();
    }
}
