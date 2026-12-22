using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

/// <summary>Tests unitaires des étapes simples, chacune appliquée seule.</summary>
public sealed class SimpleStepsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static CleaningEntry Entry(int id, string text, Speaker? speaker = null, SceneChannel channel = SceneChannel.Say, bool isRoll = false)
    {
        var entry = new SceneEntry(id, T0.AddSeconds(id), channel, null, speaker, text);
        return new CleaningEntry(entry, isRoll);
    }

    // ---------------------------------------------------------------- ManualOverrideStep

    [Fact]
    public void ManualOverride_Hide_Masks()
    {
        var scene = new Scene();
        scene.Overrides[1] = EntryOverride.Hide;
        var e = Entry(1, "texte", Alice);

        new ManualOverrideStep().Apply(scene, [e]);

        e.IsHidden.Should().BeTrue();
        e.Reason.Should().Be(HiddenReason.Manual);
    }

    [Fact]
    public void ManualOverride_Show_SetsForceShowWithoutHiding()
    {
        var scene = new Scene();
        scene.Overrides[1] = EntryOverride.Show;
        var e = Entry(1, "texte", Alice);

        new ManualOverrideStep().Apply(scene, [e]);

        e.IsHidden.Should().BeFalse();
        e.ForceShow.Should().BeTrue();
    }

    [Fact]
    public void ManualOverride_WithoutOverride_DoesNothing()
    {
        var e = Entry(1, "texte", Alice);

        new ManualOverrideStep().Apply(new Scene(), [e]);

        e.IsHidden.Should().BeFalse();
        e.ForceShow.Should().BeFalse();
    }

    // ---------------------------------------------------------------- ExcludedSpeakersStep

    [Fact]
    public void ExcludedSpeakers_MasksExcludedKey()
    {
        var scene = new Scene();
        scene.ExcludedSpeakers.Add(Bob.Key);
        var excluded = Entry(1, "texte", Bob);
        var kept = Entry(2, "texte", Alice);

        new ExcludedSpeakersStep().Apply(scene, [excluded, kept]);

        excluded.IsHidden.Should().BeTrue();
        excluded.Reason.Should().Be(HiddenReason.ExcludedSpeaker);
        kept.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void ExcludedSpeakers_NullSpeaker_NotExcluded()
    {
        var scene = new Scene();
        scene.ExcludedSpeakers.Add("n'importe quoi");
        var e = Entry(1, "texte", speaker: null);

        new ExcludedSpeakersStep().Apply(scene, [e]);

        e.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void ExcludedSpeakers_ForceShow_Skips()
    {
        var scene = new Scene();
        scene.ExcludedSpeakers.Add(Bob.Key);
        var e = Entry(1, "texte", Bob);
        e.ForceShow = true;

        new ExcludedSpeakersStep().Apply(scene, [e]);

        e.IsHidden.Should().BeFalse();
    }

    // ---------------------------------------------------------------- RollsStep

    [Fact]
    public void Rolls_KeepRollsEnabled_DoesNothing()
    {
        var scene = new Scene { Cleaning = new CleaningOptions { KeepRolls = true } };
        var e = Entry(1, "jet", Alice, isRoll: true);

        new RollsStep().Apply(scene, [e]);

        e.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void Rolls_Disabled_MasksRollsOnly()
    {
        var scene = new Scene { Cleaning = new CleaningOptions { KeepRolls = false } };
        var roll = Entry(1, "jet", Alice, isRoll: true);
        var normal = Entry(2, "texte", Alice);

        new RollsStep().Apply(scene, [roll, normal]);

        roll.IsHidden.Should().BeTrue();
        roll.Reason.Should().Be(HiddenReason.RollsDisabled);
        normal.IsHidden.Should().BeFalse();
    }

    [Fact]
    public void Rolls_ForceShow_Skips()
    {
        var scene = new Scene { Cleaning = new CleaningOptions { KeepRolls = false } };
        var e = Entry(1, "jet", Alice, isRoll: true);
        e.ForceShow = true;

        new RollsStep().Apply(scene, [e]);

        e.IsHidden.Should().BeFalse();
    }
}
