using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

public sealed class DoubleParenthesesSmileyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    [Theory]
    [InlineData("((Merci ^^)) HELP", "HELP")]
    [InlineData("Elle rit. ((désolée :)))", "Elle rit.")]
    [InlineData("((haha :))) HELP", "HELP")]
    [InlineData("((merci :)) et bisous)) ok", "ok")]
    public void SmileyClose_VisibleExamples(string input, string expected)
    {
        foreach (var enabled in new[] { false, true })
        {
            var entry = Apply(input, enabled);

            entry.IsHidden.Should().BeFalse("CleanSimpleParentheses = {0}", enabled);
            entry.Text.Should().Be(expected, "CleanSimpleParentheses = {0}", enabled);
        }
    }

    [Fact]
    public void SmileyClose_FullyEnclosedExample_MasksWithBothOptions()
    {
        foreach (var enabled in new[] { false, true })
        {
            var entry = Apply("((Merci ^^))", enabled);

            entry.IsHidden.Should().BeTrue("CleanSimpleParentheses = {0}", enabled);
            entry.Reason.Should().Be(HiddenReason.OutOfCharacter);
        }
    }

    [Theory]
    [InlineData("haha :))")]
    [InlineData("haha :)))")]
    [InlineData(":((")]
    public void SmileyClose_WithoutOpen_RemainsIntact(string input)
    {
        foreach (var enabled in new[] { false, true })
        {
            var entry = Apply(input, enabled);

            entry.IsHidden.Should().BeFalse("CleanSimpleParentheses = {0}", enabled);
            entry.Text.Should().Be(input, "CleanSimpleParentheses = {0}", enabled);
        }
    }

    [Fact]
    public void SmileyClose_UnclosedOpen_StillRemovesToEnd()
    {
        foreach (var enabled in new[] { false, true })
        {
            var entry = Apply("((jamais refermé", enabled);

            entry.IsHidden.Should().BeTrue("CleanSimpleParentheses = {0}", enabled);
            entry.Reason.Should().Be(HiddenReason.OutOfCharacter);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SmileyClose_DoesNotLeaveOpenPendingForFollowingMessages(bool enabled)
    {
        var first = Entry(1, "((Merci ^^))", T0);
        var middle = Entry(2, "Elle sourit.", T0.AddSeconds(10));
        var last = Entry(3, "je reviens ))", T0.AddSeconds(20));

        Apply(enabled, first, middle, last);

        first.IsHidden.Should().BeTrue();
        middle.IsHidden.Should().BeFalse("l'ouverture du premier message est déjà fermée");
        middle.Text.Should().Be("Elle sourit.");
        last.IsHidden.Should().BeTrue("le dernier « )) » est orphelin");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SmileyClose_MultiMessageCase_KeepsCurrentResult(bool enabled)
    {
        var opener = Entry(1, "((je reviens", T0);
        var closer = Entry(2, "désolé ^^))", T0.AddSeconds(30));

        Apply(enabled, opener, closer);

        opener.IsHidden.Should().BeTrue();
        closer.IsHidden.Should().BeFalse();
        closer.Text.Should().Be("désolé ^^))");
    }

    private static CleaningEntry Apply(string text, bool enabled)
    {
        var entry = Entry(1, text, T0);
        Apply(enabled, entry);
        return entry;
    }

    private static void Apply(bool enabled, params CleaningEntry[] entries)
        => new HrpStep().Apply(Scene(enabled), entries.ToList());

    private static CleaningEntry Entry(int id, string text, DateTimeOffset at)
    {
        var entry = new SceneEntry(id, at, SceneChannel.Say, null, Alice, text);
        return new CleaningEntry(entry, RollDetector.IsRoll(entry));
    }

    private static Scene Scene(bool enabled) => new()
    {
        Cleaning = new CleaningOptions { CleanSimpleParentheses = enabled },
    };
}
