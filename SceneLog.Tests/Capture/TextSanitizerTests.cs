using FluentAssertions;
using SceneLog.Domain.Capture;
using Xunit;

namespace SceneLog.Tests.Capture;

public sealed class TextSanitizerTests
{
    [Fact]
    public void Sanitize_TextWithoutSpecialCharacters_ReturnsIdenticalText()
    {
        const string text = "Bonsoir à tous !";

        var result = TextSanitizer.Sanitize(text);

        result.Should().Be(text);
    }

    [Fact]
    public void Sanitize_AccentsQuotesDashesAndApostrophes_ArePreserved()
    {
        const string text = "L'été à l'aube — « oui »… c'est l'hiver, æther & cie";

        var result = TextSanitizer.Sanitize(text);

        result.Should().Be(text);
    }

    [Fact]
    public void Sanitize_PrivateUseCharacters_AreRemoved()
    {
        var text = "Hello\uE000\uE001\uF8FF world";

        var result = TextSanitizer.Sanitize(text);

        result.Should().Be("Hello world");
    }

    [Fact]
    public void Sanitize_ControlCharacters_AreRemoved()
    {
        var text = "Hello\u0000\u0007\u001F\u007F\u0085world";

        var result = TextSanitizer.Sanitize(text);

        result.Should().Be("Helloworld");
    }

    [Fact]
    public void Sanitize_MultipleSpaces_AreCollapsed()
    {
        var result = TextSanitizer.Sanitize("Hello   beautiful    world");

        result.Should().Be("Hello beautiful world");
    }

    [Fact]
    public void Sanitize_LeadingAndTrailingSpaces_AreTrimmed()
    {
        var result = TextSanitizer.Sanitize("   Hello world   ");

        result.Should().Be("Hello world");
    }

    [Fact]
    public void Sanitize_OnlySpecialCharacters_ReturnsEmpty()
    {
        var result = TextSanitizer.Sanitize("\uE000\uE001   \u0007");

        result.Should().BeEmpty();
    }

    [Fact]
    public void Sanitize_CrLfAndTab_BecomeCollapsedSpaces()
    {
        TextSanitizer.Sanitize("Hello\r\nworld\t!").Should().Be("Hello world !");
        TextSanitizer.Sanitize("a\nb").Should().Be("a b");
    }

    [Fact]
    public void Sanitize_NullOrEmpty_ReturnsEmpty()
    {
        TextSanitizer.Sanitize(null!).Should().BeEmpty();
        TextSanitizer.Sanitize(string.Empty).Should().BeEmpty();
    }
}
