using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

public sealed class RejoinStepTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static CleaningEntry Entry(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say, int? channelIndex = null, DateTimeOffset? at = null, bool isRoll = false)
    {
        var entry = new SceneEntry(id, at ?? T0.AddSeconds(id * 10), channel, channelIndex, speaker, text);
        return new CleaningEntry(entry, isRoll);
    }

    private static List<RejoinGroup> Apply(params CleaningEntry[] entries)
        => new RejoinStep().Apply(new Scene(), entries.ToList());

    private static CleaningEntry[] AliceSays(params string[] texts)
        => texts.Select((t, i) => Entry(i + 1, t, Alice)).ToArray();

    // ---------------------------------------------------------------- Indice 1 : numérotation

    [Fact]
    public void Numbering_Parenthesized_RejoinsAndRemovesMarkers()
    {
        var groups = Apply(AliceSays("(1/2) pomme", "(2/2) poire"));

        groups.Should().ContainSingle();
        groups[0].Parts.Should().HaveCount(2);
        groups[0].Text.Should().Be("pomme poire");
    }

    [Fact]
    public void Numbering_Bare_RejoinsAndRemovesMarkers()
    {
        var groups = Apply(AliceSays("1/2 pomme", "2/2 poire"));

        groups.Should().ContainSingle();
        groups[0].Text.Should().Be("pomme poire");
    }

    [Fact]
    public void Numbering_Isolated_StaysIntact()
    {
        var groups = Apply(AliceSays("1/2 pomme"));

        groups.Should().ContainSingle();
        groups[0].Parts.Should().ContainSingle();
        groups[0].Text.Should().Be("1/2 pomme");
    }

    [Fact]
    public void Numbering_DifferentTotal_NoRejoin()
    {
        var groups = Apply(AliceSays("(1/2) pomme", "(2/3) poire"));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void Numbering_NotSequential_NoRejoin()
    {
        var groups = Apply(AliceSays("(1/2) pomme", "(1/2) poire"));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void Numbering_FourPartChain()
    {
        var groups = Apply(AliceSays("(1/4) un", "(2/4) deux", "(3/4) trois", "(4/4) quatre"));

        groups.Should().ContainSingle();
        groups[0].Parts.Should().HaveCount(4);
        groups[0].Text.Should().Be("un deux trois quatre");
    }

    // Retouche 7 : une numérotation n'est valide que si 1 ≤ n ≤ total.

    [Fact]
    public void Numbering_NGreaterThanTotal_IsInvalid_NoRejoin()
    {
        // « 24/12 » : 24 > 12 → ce n'est pas une numérotation, une date.
        var groups = Apply(AliceSays("On part le 24/12", "On revient le 25/12"));

        groups.Should().HaveCount(2);
        groups[0].Text.Should().Be("On part le 24/12");
        groups[1].Text.Should().Be("On revient le 25/12");
    }

    [Fact]
    public void Numbering_Zero_IsInvalid_NoRejoin()
    {
        var groups = Apply(AliceSays("0/5 pomme", "1/5 poire"));

        groups.Should().HaveCount(2);
    }

    // Retouche 7 : la numérotation n'est retirée que des morceaux recollés grâce à elle.

    [Fact]
    public void LongMessage_RejoinedByLength_KeepsNumberingMarker()
    {
        // « 3/4 » est une numérotation valide, mais le recollage se fait par la longueur :
        // le marqueur doit être conservé.
        var longText = new string('a', 400) + " les 3/4";
        var groups = Apply(AliceSays(longText, "suite du texte"));

        groups.Should().ContainSingle();
        groups[0].Parts.Should().HaveCount(2);
        groups[0].Text.Should().EndWith("les 3/4 suite du texte");
    }

    // ---------------------------------------------------------------- Indice 2 : marqueur de fin

    [Theory]
    [InlineData("foo >", "foo")]
    [InlineData("foo >>", "foo")]
    [InlineData("foo →", "foo")]
    [InlineData("foo +", "foo")]
    [InlineData("foo […]", "foo")]
    [InlineData("foo [...]", "foo")]
    [InlineData("foo (suite)", "foo")]
    public void EndMarker_RejoinsAndRemovesMarker(string first, string expectedFirst)
    {
        var groups = Apply(AliceSays(first, "bar"));

        groups.Should().ContainSingle();
        groups[0].Text.Should().Be($"{expectedFirst} bar");
    }

    // ---------------------------------------------------------------- Indice 3 : marqueur de début

    [Theory]
    [InlineData("> bar", "bar")]
    [InlineData("→ bar", "bar")]
    [InlineData("[…] bar", "bar")]
    [InlineData("[...] bar", "bar")]
    [InlineData("(suite) bar", "bar")]
    public void StartMarker_RejoinsAndRemovesMarker(string second, string expectedSecond)
    {
        var groups = Apply(AliceSays("foo", second));

        groups.Should().ContainSingle();
        groups[0].Text.Should().Be($"foo {expectedSecond}");
    }

    [Fact]
    public void EllipsisAlone_IsNotAMarker()
    {
        var groups = Apply(AliceSays("foo …", "bar"));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void ThreeDotsAlone_IsNotAMarker()
    {
        var groups = Apply(AliceSays("foo ...", "bar"));

        groups.Should().HaveCount(2);
    }

    // ---------------------------------------------------------------- Indice 4 : message long

    [Fact]
    public void LongMessage_Over400BytesWithoutFinalPunctuation_Rejoins()
    {
        var longText = new string('a', 450); // 450 octets UTF-8, sans ponctuation finale
        var groups = Apply(AliceSays(longText, "suite"));

        groups.Should().ContainSingle();
        groups[0].Parts.Should().HaveCount(2);
    }

    [Fact]
    public void LongMessage_EndingWithPeriod_NoRejoin()
    {
        var longText = new string('a', 449) + ".";
        var groups = Apply(AliceSays(longText, "suite"));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void LongMessage_EndingWithClosingQuote_NoRejoin()
    {
        var longText = new string('a', 449) + "»";
        var groups = Apply(AliceSays(longText, "suite"));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void LongMessage_Under400Bytes_NoRejoin()
    {
        var longText = new string('a', 399);
        var groups = Apply(AliceSays(longText, "suite"));

        groups.Should().HaveCount(2);
    }

    // ---------------------------------------------------------------- Écart et chaînes

    [Fact]
    public void Gap121Seconds_NoRejoin()
    {
        var first = Entry(1, "foo >", Alice, at: T0);
        var second = Entry(2, "bar", Alice, at: T0.AddSeconds(121));

        var groups = Apply(first, second);

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void Gap120Seconds_Rejoins()
    {
        var first = Entry(1, "foo >", Alice, at: T0);
        var second = Entry(2, "bar", Alice, at: T0.AddSeconds(120));

        var groups = Apply(first, second);

        groups.Should().ContainSingle();
    }

    [Fact]
    public void Gap_MeasuredBetweenNeighboringParts()
    {
        // Chaque écart voisin est de 100 s (≤ 120), bien que le total dépasse 120 s.
        var groups = Apply(
            Entry(1, "(1/3) un", Alice, at: T0),
            Entry(2, "(2/3) deux", Alice, at: T0.AddSeconds(100)),
            Entry(3, "(3/3) trois", Alice, at: T0.AddSeconds(200)));

        groups.Should().ContainSingle();
        groups[0].Parts.Should().HaveCount(3);
    }

    [Fact]
    public void OtherPeopleCanInterleave()
    {
        var groups = Apply(
            Entry(1, "(1/2) pomme", Alice, at: T0),
            Entry(2, "Bonjour de Bob", Bob, at: T0.AddSeconds(5)),
            Entry(3, "(2/2) poire", Alice, at: T0.AddSeconds(10)));

        var aliceGroup = groups.Single(g => g.Parts[0].Entry.Speaker == Alice);
        aliceGroup.Parts.Should().HaveCount(2);
        aliceGroup.Text.Should().Be("pomme poire");
        groups.Should().HaveCount(2); // Alice recollée + Bob seul
    }

    // ---------------------------------------------------------------- Exclusions

    [Fact]
    public void NeverRejoin_Rolls()
    {
        var groups = Apply(
            Entry(1, "foo >", Alice, isRoll: true),
            Entry(2, "bar", Alice, isRoll: true));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void NeverRejoin_StsText_InAnyDirection()
    {
        var groups = Apply(
            Entry(1, "[STS] jet >", Alice),
            Entry(2, "[STS] autre", Alice));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void NeverRejoin_StandardEmote()
    {
        var groups = Apply(
            Entry(1, "foo >", Alice, SceneChannel.StandardEmote),
            Entry(2, "bar", Alice, SceneChannel.StandardEmote));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void NeverRejoin_Random()
    {
        var groups = Apply(
            Entry(1, "foo >", Alice, SceneChannel.Random),
            Entry(2, "bar", Alice, SceneChannel.Random));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void NeverRejoin_NullSpeaker()
    {
        var groups = Apply(
            Entry(1, "foo >", speaker: null),
            Entry(2, "bar", speaker: null));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void DifferentChannelIndex_NoRejoin()
    {
        var groups = Apply(
            Entry(1, "foo >", Alice, SceneChannel.Linkshell, channelIndex: 1),
            Entry(2, "bar", Alice, SceneChannel.Linkshell, channelIndex: 2));

        groups.Should().HaveCount(2);
    }

    [Fact]
    public void DifferentSpeaker_NoRejoin()
    {
        var groups = Apply(
            Entry(1, "foo >", Alice),
            Entry(2, "bar", Bob));

        groups.Should().HaveCount(2);
    }

    // ---------------------------------------------------------------- Ordre

    [Fact]
    public void Groups_AreOrderedByFirstPartId()
    {
        var groups = Apply(
            Entry(1, "premier", Alice, at: T0),
            Entry(2, "foo >", Alice, at: T0.AddSeconds(10)),
            Entry(3, "bar", Alice, at: T0.AddSeconds(20)),
            Entry(4, "dernier", Bob, at: T0.AddSeconds(30)));

        groups.Select(g => g.Parts[0].Entry.Id).Should().Equal(1, 2, 4);
        groups[1].Parts.Should().HaveCount(2); // foo > + bar recollés
    }
}
