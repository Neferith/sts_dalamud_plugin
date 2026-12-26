using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de la taille des champs de texte.</summary>
public sealed class TextCapacityTests
{
    /// <summary>Un texte déjà trop long garde toute sa place, accents compris.</summary>
    [Theory]
    [InlineData("", 4, 4)]
    [InlineData("abcd", 4, 4)]
    [InlineData("éé", 4, 4)]
    [InlineData("abcdef", 4, 6)]
    [InlineData("ééé", 4, 6)]
    public void For_NeCoupeJamaisLeTexteActuel(string value, int maxLength, int expected)
        => TextCapacity.For(value, maxLength).Should().Be(expected);
}
