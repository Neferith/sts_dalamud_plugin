using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

public sealed class SimpleParenthesesTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    [Theory]
    [InlineData("(BONJOUR) HELP", "HELP")]
    [InlineData("Il sourit (brb) et s'assoit.", "Il sourit et s'assoit.")]
    [InlineData("Elle sourit (un peu (beaucoup))", "Elle sourit")]
    public void ClosedGroups_RemovedEverywhere(string input, string expected)
    {
        var entry = Apply(input);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(expected);
        entry.Removals.Should().ContainSingle("un groupe et ses imbriqués ne comptent que pour un retrait");
    }

    [Fact]
    public void ClosedGroupWithoutRemainingText_MasksOutOfCharacter()
    {
        var entry = Apply("(BONJOUR)");

        entry.IsHidden.Should().BeTrue();
        entry.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Theory]
    [InlineData("(1/3) pomme")]
    [InlineData("pomme (1/3)")]
    [InlineData("(suite) de la phrase")]
    [InlineData("de la phrase (suite)")]
    public void RejoinMarkers_PreservedEverywhere(string text)
    {
        var entry = Apply(text);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(text);
        entry.Removals.Should().BeEmpty();
    }

    [Fact]
    public void UnclosedGroup_PreservesOpeningButRemovesLaterClosedGroup()
    {
        var entry = Apply("Elle (hésite (brb) encore");

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be("Elle (hésite encore");
    }

    [Theory]
    [InlineData("a)")]
    [InlineData(":)")]
    [InlineData(";)")]
    [InlineData(":(")]
    public void UnmatchedCloseAndSmileys_Intact(string text)
    {
        var entry = Apply(text);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(text);
    }

    [Fact]
    public void ManualShow_SimpleGroupsIntact()
    {
        var entry = Entry(1, "(BONJOUR) HELP");
        entry.ForceShow = true;

        Apply(Scene(), entry);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be("(BONJOUR) HELP");
    }

    [Fact]
    public void PlaceChange_SimpleGroupsIntact()
    {
        var entry = Entry(1, "(BONJOUR) HELP", SceneChannel.PlaceChange);

        Apply(Scene(), entry);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be("(BONJOUR) HELP");
    }

    [Theory]
    [InlineData("[STS] Test (avantage)", "[STS] Test (avantage)")]
    [InlineData("[STS] Test ((avantage))", "[STS] Test")]
    public void Roll_NoSimpleRemovalButDoubleParenthesesKeepCurrentTreatment(
        string input,
        string expected)
    {
        var entry = Apply(input);

        entry.IsRoll.Should().BeTrue();
        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData("(BONJOUR) HELP")]
    [InlineData("Il sourit (brb) et s'assoit.")]
    public void DisabledOption_NoSimpleGroupRemoved(string text)
    {
        var entry = Apply(text, enabled: false);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(text);
        entry.Removals.Should().BeEmpty();
    }

    [Theory]
    [InlineData("(Merci ^^) HELP", "HELP")]
    [InlineData("(a ^^) texte (b)", "texte")]
    [InlineData("(merci :) et bisous) ok", "ok")]
    [InlineData("(merci :) HELP", "HELP")]
    [InlineData("(a (b ^) c)) suite", "suite")]
    public void SmileyClosesDepthOneOnlyWithoutNormalCloseFarther(
        string input,
        string expected)
    {
        var entry = Apply(input);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData("  (a)   texte   (b)  ", "texte")]
    [InlineData("Il sourit (brb), puis part.", "Il sourit, puis part.")]
    [InlineData("Il sourit (brb)…", "Il sourit…")]
    [InlineData("Il sourit (brb) !", "Il sourit !")]
    [InlineData("Il sourit (brb) ?", "Il sourit ?")]
    [InlineData("Il sourit (brb) ;", "Il sourit ;")]
    [InlineData("Il sourit (brb) :", "Il sourit :")]
    [InlineData("prêt(e)s", "prêts")]
    [InlineData("Bonjour . (brb)", "Bonjour .")]
    [InlineData("Elle sourit ((brb)).", "Elle sourit.")]
    public void Removals_NormalizeSpacesWithoutAddingAny(string input, string expected)
    {
        var entry = Apply(input);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData("(brb) !")]
    [InlineData("(brb) ?")]
    public void RemovalWithoutLetterOrDigit_Masks(string input)
    {
        var entry = Apply(input);

        entry.IsHidden.Should().BeTrue();
        entry.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Theory]
    [InlineData("(brb) …", "…")]
    [InlineData("(brb) ...", "...")]
    [InlineData("(brb) 42", "42")]
    [InlineData("!", "!")]
    [InlineData("  Bonjour  !  ", "  Bonjour  !  ")]
    public void RemainingText_VisibleAndUnchangedWithoutRemoval(string input, string expected)
    {
        var entry = Apply(input);

        entry.IsHidden.Should().BeFalse();
        entry.Text.Should().Be(expected);
    }

    private static CleaningEntry Apply(string text, bool enabled = true)
    {
        var entry = Entry(1, text);
        Apply(Scene(enabled), entry);
        return entry;
    }

    private static void Apply(Scene scene, params CleaningEntry[] entries)
        => new HrpStep().Apply(scene, entries.ToList());

    private static CleaningEntry Entry(
        int id,
        string text,
        SceneChannel channel = SceneChannel.Say)
    {
        var entry = new SceneEntry(id, T0.AddSeconds(id), channel, null, Alice, text);
        return new CleaningEntry(entry, RollDetector.IsRoll(entry));
    }

    private static Scene Scene(bool enabled = true) => new()
    {
        Title = "Scène",
        Cleaning = new CleaningOptions { CleanSimpleParentheses = enabled },
    };
}
