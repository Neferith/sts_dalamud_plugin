using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

/// <summary>Tests du nettoyage et de la visibilité des changements de lieu.</summary>
public sealed class PlaceChangeCleaningTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static SceneEntry Entry(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say, DateTimeOffset? at = null)
        => new(id, at ?? T0.AddSeconds(id * 10), channel, null, speaker, text);

    private static SceneEntry PlaceChange(int id, string place)
        => Entry(id, place, channel: SceneChannel.PlaceChange);


    [Fact]
    public void PlaceChange_InterruptsRejoin()
    {
        // Sans le PlaceChange, « (1/2) pomme » et « (2/2) poire » se recolleraient.
        var scene = new Scene { StartGamePlace = "A" };
        var entries = new[]
        {
            Entry(1, "(1/2) pomme", Alice),
            PlaceChange(2, "B"),
            Entry(3, "(2/2) poire", Alice),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        cleaned.Lines.Should().HaveCount(3);
        cleaned.Lines.Select(l => l.Channel).Should().Equal(
            SceneChannel.Say, SceneChannel.PlaceChange, SceneChannel.Say);
        cleaned.Lines[0].Text.Should().Be("(1/2) pomme");
        cleaned.Lines[2].Text.Should().Be("(2/2) poire");
        cleaned.Hidden.Should().BeEmpty();
    }

    [Fact]
    public void PlaceChange_NeverRejoined_OwnLine()
    {
        var scene = new Scene { StartGamePlace = "A" };
        var entries = new[]
        {
            Entry(1, "un", Alice),
            PlaceChange(2, "B"),
            Entry(3, "deux", Alice),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        var placeLine = cleaned.Lines.Should().ContainSingle(l => l.Channel == SceneChannel.PlaceChange).Which;
        placeLine.SourceIds.Should().Equal(2);
        placeLine.Text.Should().Be("B");
        placeLine.Speaker.Should().BeNull();
        placeLine.DisplayName.Should().BeEmpty();
        placeLine.IsRoll.Should().BeFalse();
    }


    [Fact]
    public void PlaceChange_WithVisibleLineAfter_Shown()
    {
        var scene = new Scene { StartGamePlace = "A" };
        var entries = new[]
        {
            PlaceChange(1, "B"),
            Entry(2, "bonjour", Alice),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        cleaned.Lines.Select(l => l.Channel).Should().Equal(SceneChannel.PlaceChange, SceneChannel.Say);
        cleaned.Hidden.Should().BeEmpty();
    }

    [Fact]
    public void PlaceChange_NoVisibleLineAfter_Hidden()
    {
        var scene = new Scene { StartGamePlace = "A", ExcludedSpeakers = ["Bob@MondeB"] };
        var entries = new[]
        {
            PlaceChange(1, "B"),
            Entry(2, "caché", Bob),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        cleaned.Lines.Should().BeEmpty();
        cleaned.Hidden.Should().Contain(h => h.Id == 1 && h.Reason == HiddenReason.OrphanPlaceChange);
        cleaned.Hidden.Should().Contain(h => h.Id == 2 && h.Reason == HiddenReason.ExcludedSpeaker);
    }

    [Fact]
    public void PlaceChange_SameAsLastDisplayed_Hidden()
    {
        var scene = new Scene { StartGamePlace = "A" };
        var entries = new[]
        {
            PlaceChange(1, "A"),
            Entry(2, "bonjour", Alice),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        cleaned.Lines.Should().ContainSingle().Which.Channel.Should().Be(SceneChannel.Say);
        cleaned.Hidden.Should().ContainSingle(h => h.Id == 1 && h.Reason == HiddenReason.DuplicatePlaceChange);
    }

    [Fact]
    public void PlaceChange_A_B_A_WithoutVisibleLine_NoSeparator()
    {
        var scene = new Scene { StartGamePlace = "A", ExcludedSpeakers = ["Bob@MondeB"] };
        var entries = new[]
        {
            PlaceChange(1, "B"),
            Entry(2, "caché", Bob),
            PlaceChange(3, "A"),
            Entry(4, "retour", Alice),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        // PlaceChange B : aucune ligne visible avant le PlaceChange suivant → orphelin.
        // PlaceChange A : lieu déjà affiché (B n'a jamais été affiché) → doublon.
        cleaned.Lines.Should().ContainSingle().Which.Text.Should().Be("retour");
        cleaned.Hidden.Should().Contain(h => h.Id == 1 && h.Reason == HiddenReason.OrphanPlaceChange);
        cleaned.Hidden.Should().Contain(h => h.Id == 3 && h.Reason == HiddenReason.DuplicatePlaceChange);
    }

    [Fact]
    public void PlaceChange_A_B_A_WithVisibleLines_BothSeparatorsShown()
    {
        var scene = new Scene { StartGamePlace = "A" };
        var entries = new[]
        {
            PlaceChange(1, "B"),
            Entry(2, "à B", Alice),
            PlaceChange(3, "A"),
            Entry(4, "retour à A", Alice),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        cleaned.Lines.Select(l => l.Channel).Should().Equal(
            SceneChannel.PlaceChange, SceneChannel.Say, SceneChannel.PlaceChange, SceneChannel.Say);
        cleaned.Hidden.Should().BeEmpty();
    }


    [Fact]
    public void PlaceChange_ManualShowOnFollowingMessage_MakesItVisible()
    {
        // Les choix manuels précèdent le calcul des lieux : un « Show » rend la ligne visible.
        var scene = new Scene
        {
            StartGamePlace = "A",
            ExcludedSpeakers = ["Bob@MondeB"],
            Overrides = { [2] = EntryOverride.Show },
        };
        var entries = new[]
        {
            PlaceChange(1, "B"),
            Entry(2, "montré manuellement", Bob),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        cleaned.Lines.Select(l => l.Channel).Should().Equal(SceneChannel.PlaceChange, SceneChannel.Say);
        cleaned.Hidden.Should().BeEmpty();
    }

    [Fact]
    public void PlaceChange_ManualHide_KeepsHidden()
    {
        var scene = new Scene
        {
            StartGamePlace = "A",
            Overrides = { [1] = EntryOverride.Hide },
        };
        var entries = new[]
        {
            PlaceChange(1, "B"),
            Entry(2, "bonjour", Alice),
        };

        var cleaned = SceneCleaner.Clean(scene, entries);

        cleaned.Lines.Should().ContainSingle().Which.Channel.Should().Be(SceneChannel.Say);
        cleaned.Hidden.Should().ContainSingle(h => h.Id == 1 && h.Reason == HiddenReason.Manual);
    }
}
