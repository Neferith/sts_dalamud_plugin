using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de la troncature mesurée.</summary>
public sealed class TextTruncatorTests
{
    /// <summary>Vérifie les textes qui tiennent, la troncature, la largeur nulle et l'Unicode.</summary>
    [Fact]
    public void Truncate_RespecteLaLargeurEtLesElementsUnicode()
    {
        TextTruncator.Truncate("abc", 3f, MeasureRunes).Should().Be("abc");
        TextTruncator.Truncate("abcdefgh", 5f, MeasureRunes).Should().Be("abcd…");
        TextTruncator.Truncate("abc", 0f, MeasureRunes).Should().BeEmpty();
        TextTruncator.Truncate("A😀B", 2f, MeasureRunes).Should().Be("A…");
    }

    private static float MeasureRunes(string text)
    {
        var count = 0;
        foreach (var _ in text.EnumerateRunes())
            count++;
        return count;
    }
}
