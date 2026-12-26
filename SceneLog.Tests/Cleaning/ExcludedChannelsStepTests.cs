using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

/// <summary>Tests unitaires de l'étape « canaux exclus », appliquée seule.</summary>
public sealed class ExcludedChannelsStepTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    private static CleaningEntry Entry(int id, SceneChannel channel, string text = "texte")
    {
        var entry = new SceneEntry(id, T0.AddSeconds(id), channel, null, Alice, text);
        return new CleaningEntry(entry, isRoll: false);
    }

    [Fact]
    public void ExcludedChannel_MasksEntryWithReason()
    {
        var scene = new Scene();
        scene.ExcludedChannels.Add(SceneChannel.Party);
        var party = Entry(1, SceneChannel.Party);
        var say = Entry(2, SceneChannel.Say);

        new ExcludedChannelsStep().Apply(scene, [party, say]);

        party.IsHidden.Should().BeTrue();
        party.Reason.Should().Be(HiddenReason.ExcludedChannel);
        say.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void ExcludedChannels_Empty_MasksNothing()
    {
        var e = Entry(1, SceneChannel.Party);

        new ExcludedChannelsStep().Apply(new Scene(), [e]);

        e.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void ExcludedChannel_ForceShow_Skips()
    {
        var scene = new Scene();
        scene.ExcludedChannels.Add(SceneChannel.Party);
        var e = Entry(1, SceneChannel.Party);
        e.ForceShow = true;

        new ExcludedChannelsStep().Apply(scene, [e]);

        e.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void ExcludedChannel_AlreadyHidden_KeepsOriginalReason()
    {
        var scene = new Scene();
        scene.ExcludedChannels.Add(SceneChannel.Party);
        var e = Entry(1, SceneChannel.Party);
        e.Hide(HiddenReason.Manual);

        new ExcludedChannelsStep().Apply(scene, [e]);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.Manual);
    }
}
