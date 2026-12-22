using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

public sealed class HrpStepTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static CleaningEntry Entry(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say, int? channelIndex = null, DateTimeOffset? at = null)
    {
        var entry = new SceneEntry(id, at ?? T0.AddSeconds(id), channel, channelIndex, speaker, text);
        return new CleaningEntry(entry, RollDetector.IsRoll(entry));
    }

    private static Scene Scene(bool simpleParentheses = false) => new()
    {
        Cleaning = new CleaningOptions { CleanSimpleParentheses = simpleParentheses },
    };

    private static void Apply(Scene scene, params CleaningEntry[] entries)
        => new HrpStep().Apply(scene, entries.ToList());

    // ---------------------------------------------------------------- Tableau HRP du plan

    [Fact]
    public void FullyClosedGroup_MasksEntry()
    {
        var e = Entry(1, "((je reviens))", Alice);

        Apply(Scene(), e);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void ClosedGroup_KeepsRemainingText()
    {
        var e = Entry(1, "Elle sourit. ((brb))", Alice);

        Apply(Scene(), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("Elle sourit.");
    }

    [Fact]
    public void UnclosedOpening_RemovesFromOpening_AndLeavesFollowingIntact()
    {
        var opener = Entry(1, "((jamais refermé", Alice, at: T0);
        var following = Entry(2, "Bonjour tout le monde", Alice, at: T0.AddSeconds(10));

        Apply(Scene(), opener, following);

        opener.IsHidden.Should().BeTrue(); // il ne reste rien
        opener.Reason.Should().Be(HiddenReason.OutOfCharacter);
        following.IsHidden.Should().BeFalse();
        following.Text.Should().Be("Bonjour tout le monde");
    }

    [Fact]
    public void UnclosedOpening_KeepsTextBeforeOpening()
    {
        var e = Entry(1, "Bonjour (( je reviens", Alice, at: T0);

        Apply(Scene(), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("Bonjour");
    }

    [Fact]
    public void OrphanClose_MasksEntry()
    {
        var e = Entry(1, "je reviens ))", Alice);

        Apply(Scene(), e);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void SmileyDoubleClose_IsIntact()
    {
        var e = Entry(1, "haha :))", Alice);

        Apply(Scene(), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("haha :))");
    }

    [Fact]
    public void SmileyDoubleOpen_IsIntact()
    {
        var e = Entry(1, ":((", Alice);

        Apply(Scene(), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be(":((");
    }

    [Fact]
    public void SimpleParentheses_IntactByDefault()
    {
        var e = Entry(1, "(elle hésite)", Alice);

        Apply(Scene(), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("(elle hésite)");
    }

    // ---------------------------------------------------------------- Multi-messages

    [Fact]
    public void MultiMessage_BothMasked_WhenCloseWithin60Seconds()
    {
        var opener = Entry(1, "((message long", Alice, at: T0);
        var closer = Entry(2, "la suite))", Alice, at: T0.AddSeconds(30));

        Apply(Scene(), opener, closer);

        opener.IsHidden.Should().BeTrue();
        closer.IsHidden.Should().BeTrue();
    }

    [Fact]
    public void MultiMessage_CloserKeepsTextAfterClose()
    {
        var opener = Entry(1, "((message long", Alice, at: T0);
        var closer = Entry(2, "la suite)) et me voilà", Alice, at: T0.AddSeconds(30));

        Apply(Scene(), opener, closer);

        opener.IsHidden.Should().BeTrue();
        closer.IsHidden.Should().BeFalse();
        closer.Text.Should().Be("et me voilà");
    }

    [Fact]
    public void MultiMessage_OtherPeopleCanInterleave()
    {
        var opener = Entry(1, "((message long", Alice, at: T0);
        var other = Entry(2, "Bonjour )) de Bob", Bob, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite))", Alice, at: T0.AddSeconds(30));

        Apply(Scene(), opener, other, closer);

        opener.IsHidden.Should().BeTrue();
        closer.IsHidden.Should().BeTrue();
        // Le « )) » de Bob ne ferme pas celui d'Alice ; Bob n'a pas d'ouverture → orphelin.
        other.IsHidden.Should().BeTrue();
    }

    [Fact]
    public void MultiMessage_OtherPeopleMessageWithoutClose_StaysIntact()
    {
        var opener = Entry(1, "((message long", Alice, at: T0);
        var other = Entry(2, "Bonjour de Bob", Bob, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite))", Alice, at: T0.AddSeconds(30));

        Apply(Scene(), opener, other, closer);

        other.IsHidden.Should().BeFalse();
        other.Text.Should().Be("Bonjour de Bob");
    }

    [Fact]
    public void MultiMessage_NoCloseAtAll_OnlyOpenerTouched()
    {
        var opener = Entry(1, "((message long", Alice, at: T0);
        var following = Entry(2, "encore du bla", Alice, at: T0.AddSeconds(10));
        var later = Entry(3, "toujours du bla", Alice, at: T0.AddSeconds(120));

        Apply(Scene(), opener, following, later);

        opener.IsHidden.Should().BeTrue();
        following.IsHidden.Should().BeFalse();
        following.Text.Should().Be("encore du bla");
        later.IsHidden.Should().BeFalse();
        later.Text.Should().Be("toujours du bla");
    }

    [Fact]
    public void MultiMessage_DifferentChannel_DoesNotConsumeOpener()
    {
        var opener = Entry(1, "((message long", Alice, SceneChannel.Say, at: T0);
        var otherChannel = Entry(2, "nope ))", Alice, SceneChannel.Emote, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite)) et voilà", Alice, SceneChannel.Say, at: T0.AddSeconds(20));

        Apply(Scene(), opener, otherChannel, closer);

        // Le « )) » de l'Emote n'a pas konsommé l'ouverture du Say : c'est bien le « )) »
        // du Say qui ferme, donc le texte après est conservé.
        closer.IsHidden.Should().BeFalse();
        closer.Text.Should().Be("et voilà");
        opener.IsHidden.Should().BeTrue();
        // Le « )) » de l'Emote n'a aucune ouverture de ce canal : orphelin → masqué (plan).
        otherChannel.IsHidden.Should().BeTrue();
    }

    [Fact]
    public void MultiMessage_DifferentChannelIndex_DoesNotConsumeOpener()
    {
        var opener = Entry(1, "((message long", Alice, SceneChannel.Linkshell, channelIndex: 1, at: T0);
        var otherIndex = Entry(2, "nope ))", Alice, SceneChannel.Linkshell, channelIndex: 2, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite)) et voilà", Alice, SceneChannel.Linkshell, channelIndex: 1, at: T0.AddSeconds(20));

        Apply(Scene(), opener, otherIndex, closer);

        closer.IsHidden.Should().BeFalse();
        closer.Text.Should().Be("et voilà");
        opener.IsHidden.Should().BeTrue();
        otherIndex.IsHidden.Should().BeTrue();
    }

    [Fact]
    public void MultiMessage_NullSpeaker_NoMultiMessage()
    {
        var opener = Entry(1, "((message long", speaker: null, at: T0);
        var closer = Entry(2, "la suite)) et voilà", speaker: null, at: T0.AddSeconds(30));

        Apply(Scene(), opener, closer);

        opener.IsHidden.Should().BeTrue();
        // Speaker null : l'ouverture n'est pas mise en attente, le « )) » ne peut pas être
        // konsommé ; s'il l'était, le texte « et voilà » serait conservé. Orphelin → masqué.
        closer.IsHidden.Should().BeTrue();
    }

    [Fact]
    public void MultiMessage_CloseAfter60Seconds_NotConsumedButNotOrphan()
    {
        var opener = Entry(1, "((message long", Alice, at: T0);
        var lateCloser = Entry(2, "la suite)) et voilà", Alice, at: T0.AddSeconds(61));

        Apply(Scene(), opener, lateCloser);

        opener.IsHidden.Should().BeTrue();
        // Ouverture trop ancienne pour konsommer, mais elle existe : le « )) » n'est pas
        // orphelin, le message reste intact.
        lateCloser.IsHidden.Should().BeFalse();
        lateCloser.Text.Should().Be("la suite)) et voilà");
    }

    [Fact]
    public void MultiMessage_ForceShow_SkipsHrp()
    {
        var e = Entry(1, "((je reviens))", Alice);
        e.ForceShow = true;

        Apply(Scene(), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("((je reviens))");
    }

    // ---------------------------------------------------------------- Retouche 5 : smileys et parenthèses comptées une à une

    [Fact]
    public void SimpleParentheses_SmileyCloseAtEnd_ClosesSingleOpenGroup_Masks()
    {
        var e = Entry(1, "(merci :)", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void SimpleParentheses_DoubleSmileClose_Masks()
    {
        var e = Entry(1, "(haha :))", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void SimpleParentheses_NestedGroups_CountEachParen_Masks()
    {
        var e = Entry(1, "(xD (mort de rire))", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void SimpleParentheses_GroupThenTrailingSmiley_Intact()
    {
        var e = Entry(1, "(a) texte :)", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("(a) texte :)");
    }

    [Fact]
    public void SimpleParentheses_SentenceThenSmiley_Intact()
    {
        var e = Entry(1, "Elle sourit :)", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("Elle sourit :)");
    }

    // ---------------------------------------------------------------- Retouche 6 : « )) » fermant des « ( » simples du même message

    [Fact]
    public void OrphanClose_ClosingSimpleOpensOfSameMessage_Intact()
    {
        var e = Entry(1, "Elle sourit (un peu (beaucoup))", Alice);

        Apply(Scene(), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("Elle sourit (un peu (beaucoup))");
    }

    // ---------------------------------------------------------------- Retouche 8 : messages intermédiaires HRP masqués

    [Fact]
    public void MultiMessage_IntermediatesOfSameKey_Masked()
    {
        var opener = Entry(1, "Bonjour ((je reviens", Alice, at: T0);
        var middle = Entry(2, "je suis occupational", Alice, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite))", Alice, at: T0.AddSeconds(20));

        Apply(Scene(), opener, middle, closer);

        opener.IsHidden.Should().BeFalse();
        opener.Text.Should().Be("Bonjour");
        middle.IsHidden.Should().BeTrue();
        middle.Reason.Should().Be(HiddenReason.OutOfCharacter);
        closer.IsHidden.Should().BeTrue();
    }

    [Fact]
    public void MultiMessage_IntermediateOtherSpeaker_NotMasked()
    {
        var opener = Entry(1, "((je reviens", Alice, at: T0);
        var middle = Entry(2, "Bonjour de Bob", Bob, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite))", Alice, at: T0.AddSeconds(20));

        Apply(Scene(), opener, middle, closer);

        middle.IsHidden.Should().BeFalse();
        middle.Text.Should().Be("Bonjour de Bob");
    }

    [Fact]
    public void MultiMessage_IntermediateOtherChannel_NotMasked()
    {
        var opener = Entry(1, "((je reviens", Alice, SceneChannel.Say, at: T0);
        var middle = Entry(2, "une émote", Alice, SceneChannel.Emote, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite))", Alice, SceneChannel.Say, at: T0.AddSeconds(20));

        Apply(Scene(), opener, middle, closer);

        middle.IsHidden.Should().BeFalse();
        middle.Text.Should().Be("une émote");
    }

    [Fact]
    public void MultiMessage_IntermediateForceShow_NotMasked()
    {
        var opener = Entry(1, "((je reviens", Alice, at: T0);
        var middle = Entry(2, "je suis occupational", Alice, at: T0.AddSeconds(10));
        middle.ForceShow = true;
        var closer = Entry(3, "la suite))", Alice, at: T0.AddSeconds(20));

        Apply(Scene(), opener, middle, closer);

        middle.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void MultiMessage_CloseTooLate_IntermediatesNotMasked()
    {
        var opener = Entry(1, "((je reviens", Alice, at: T0);
        var middle = Entry(2, "je suis occupational", Alice, at: T0.AddSeconds(10));
        var closer = Entry(3, "la suite))", Alice, at: T0.AddSeconds(61));

        Apply(Scene(), opener, middle, closer);

        middle.IsHidden.Should().BeFalse();
        middle.Text.Should().Be("je suis occupational");
    }

    // ---------------------------------------------------------------- CleanSimpleParentheses
    // Sémantique (retouche Vivien, lot 4) : option ACTIVÉE par défaut ; masque un message
    // entièrement entouré d'UN groupe « ( … ) » (la première parenthèse se ferme sur la
    // dernière). Une parenthèse dans une phrase reste intacte. « (1/3) » ou « (suite) »
    // seuls ne sont pas du HRP.

    [Fact]
    public void CleaningOptions_SimpleParentheses_EnabledByDefault()
    {
        new CleaningOptions().CleanSimpleParentheses.Should().BeTrue();
    }

    [Fact]
    public void SimpleParentheses_FullyEnclosed_MasksWhenEnabled()
    {
        var e = Entry(1, "(Fais une émote)", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void SimpleParentheses_FullyEnclosed_KeptWhenDisabled()
    {
        var e = Entry(1, "(Fais une émote)", Alice);

        Apply(Scene(simpleParentheses: false), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("(Fais une émote)");
    }

    [Fact]
    public void SimpleParentheses_TwoGroups_Intact()
    {
        var e = Entry(1, "(a) texte (b)", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("(a) texte (b)");
    }

    [Fact]
    public void SimpleParentheses_InsideSentence_Intact()
    {
        var e = Entry(1, "Elle sourit (un peu).", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("Elle sourit (un peu).");
    }

    [Fact]
    public void SimpleParentheses_EnclosedWithSmileyInside_Masks()
    {
        var e = Entry(1, "(Merci ^^)", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void SimpleParentheses_RejoinMarkersAlone_AreNotHrp()
    {
        var numbering = Entry(1, "(1/3)", Alice);
        var suite = Entry(2, "(suite)", Alice);

        Apply(Scene(simpleParentheses: true), numbering, suite);

        numbering.IsHidden.Should().BeFalse();
        numbering.Text.Should().Be("(1/3)");
        suite.IsHidden.Should().BeFalse();
        suite.Text.Should().Be("(suite)");
    }

    [Fact]
    public void SimpleParentheses_EnclosedButNeverClosed_Intact()
    {
        var e = Entry(1, "(jamais refermé", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("(jamais refermé");
    }

    [Fact]
    public void SimpleParentheses_ForceShow_KeepsEnclosedMessage()
    {
        var e = Entry(1, "(Fais une émote)", Alice);
        e.ForceShow = true;

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("(Fais une émote)");
    }

    [Fact]
    public void SimpleParentheses_NeverTouchesRejoinMarkers()
    {
        var numbering = Entry(1, "(1/3) pomme", Alice);
        var suite = Entry(2, "(suite) de la phrase", Alice);

        Apply(Scene(simpleParentheses: true), numbering, suite);

        numbering.Text.Should().Be("(1/3) pomme");
        suite.Text.Should().Be("(suite) de la phrase");
    }

    [Fact]
    public void SimpleParentheses_NeverTouchesSmileys()
    {
        var e = Entry(1, ":) ;) :( et :)", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be(":) ;) :( et :)");
    }

    [Fact]
    public void SimpleParentheses_UnclosedSimple_LeftIntact()
    {
        var e = Entry(1, "Elle (hésite", Alice);

        Apply(Scene(simpleParentheses: true), e);

        e.IsHidden.Should().BeFalse();
        e.Text.Should().Be("Elle (hésite");
    }
}
