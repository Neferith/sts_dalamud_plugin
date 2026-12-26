using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Capture;

/// <summary>Tests des changements de lieu, du tampon et de la reprise.</summary>
public sealed class SceneRecorderPlaceChangeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);

    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");
    private static readonly Speaker Local = new("Lia", "MondeL");

    private static (SceneRecorder Recorder, FakeTimeProvider Clock) MakeRecorder(int bufferMinutes = 10)
    {
        var clock = new FakeTimeProvider(T0);
        return (new SceneRecorder(clock, bufferMinutes), clock);
    }


    [Fact]
    public void Capture_DifferentPlace_WritesPlaceChangeThenMessage_ContinuousIds_EntryCountPlusOne()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: "A");

        recorder.Capture(SceneChannel.Say, null, Alice, "bonjour", isLocal: false, gamePlace: "B");

        var pending = recorder.PeekPending();
        pending.Should().HaveCount(2);

        // PlaceChange précède le message, avec le même horodatage et l'Id immédiatement inférieur.
        pending[0].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
        pending[0].Entry.Text.Should().Be("B");
        pending[0].Entry.Speaker.Should().BeNull();
        pending[0].Entry.ChannelIndex.Should().BeNull();
        pending[0].Entry.At.Should().Be(T0);
        pending[1].Entry.Channel.Should().Be(SceneChannel.Say);
        pending.Select(p => p.Entry.Id).Should().Equal(1, 2);

        recorder.CurrentScene!.EntryCount.Should().Be(1);
        recorder.CurrentScene.StartGamePlace.Should().Be("A");
    }

    [Fact]
    public void Capture_SamePlace_NoPlaceChange()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: "A");

        recorder.Capture(SceneChannel.Say, null, Alice, "un", isLocal: false, gamePlace: "A");
        recorder.Capture(SceneChannel.Say, null, Bob, "deux", isLocal: false, gamePlace: "A");

        recorder.PeekPending().Should().HaveCount(2);
        recorder.PeekPending().Should().OnlyContain(p => p.Entry.Channel != SceneChannel.PlaceChange);
    }

    [Fact]
    public void Capture_NullOrEmptyPlace_Ignored_LastPlaceUnchanged()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: "A");

        recorder.Capture(SceneChannel.Say, null, Alice, "un", isLocal: false, gamePlace: null);
        recorder.Capture(SceneChannel.Say, null, Alice, "deux", isLocal: false, gamePlace: "");

        recorder.PeekPending().Should().HaveCount(2);
        recorder.PeekPending().Should().OnlyContain(p => p.Entry.Channel != SceneChannel.PlaceChange);

        recorder.Capture(SceneChannel.Say, null, Alice, "trois", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().HaveCount(4);
        recorder.PeekPending()[2].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
    }

    [Fact]
    public void Capture_Paused_NoPlaceChange()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: "A");
        recorder.Pause();

        recorder.Capture(SceneChannel.Say, null, Alice, "pendant la pause", isLocal: false, gamePlace: "B");

        recorder.PendingCount.Should().Be(0);

        recorder.Resume();
        recorder.Capture(SceneChannel.Say, null, Alice, "après", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().HaveCount(2);
        recorder.PeekPending()[0].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
    }

    [Fact]
    public void Capture_OutOfSelection_NoPlaceChange()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false,
            ParticipantMode.Selected, [Alice], gamePlace: "A");

        recorder.Capture(SceneChannel.Say, null, Bob, "hors sélection", isLocal: false, gamePlace: "B");

        recorder.PendingCount.Should().Be(0);

        recorder.Capture(SceneChannel.Say, null, Alice, "dans la sélection", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().HaveCount(2);
        recorder.PeekPending()[0].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
    }

    [Fact]
    public void Capture_EmptyAfterSanitize_NoPlaceChange()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: "A");

        recorder.Capture(SceneChannel.Say, null, Alice, "\uE000\uE001", isLocal: false, gamePlace: "B");

        recorder.PendingCount.Should().Be(0);
    }

    [Fact]
    public void Capture_IdleBufferAcrossPlaces_NoPlaceChangeEntries()
    {
        var (recorder, _) = MakeRecorder();

        recorder.Capture(SceneChannel.Say, null, Alice, "un", T0, isLocal: false, gamePlace: "A");
        recorder.Capture(SceneChannel.Say, null, Bob, "deux", T0.AddMinutes(1), isLocal: false, gamePlace: "B");
        recorder.Capture(SceneChannel.Say, null, Alice, "trois", T0.AddMinutes(2), isLocal: false, gamePlace: "C");

        recorder.PendingCount.Should().Be(0);
        recorder.BufferedCount.Should().Be(3);

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: "A");
        recorder.PendingCount.Should().Be(0);
    }


    [Fact]
    public void Start_Promotion_FirstRetainedFromOtherPlace_StartsWithPlaceChange()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "ailleurs", T0, isLocal: false, gamePlace: "B");

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true, gamePlace: "A");

        var pending = recorder.PeekPending();
        pending.Should().HaveCount(2);
        pending[0].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
        pending[0].Entry.Text.Should().Be("B");
        pending[1].Entry.Channel.Should().Be(SceneChannel.Say);
        pending.Select(p => p.Entry.Id).Should().Equal(1, 2);
        recorder.CurrentScene!.EntryCount.Should().Be(1);
        recorder.CurrentScene.StartedAt.Should().Be(T0);
    }

    [Fact]
    public void Start_Promotion_TwoPlaces_PlaceChangeBeforeSecondMessage()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "un", T0, isLocal: false, gamePlace: "A");
        recorder.Capture(SceneChannel.Say, null, Bob, "deux", T0.AddMinutes(1), isLocal: false, gamePlace: "B");

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true, gamePlace: "A");

        var pending = recorder.PeekPending();
        pending.Select(p => p.Entry.Channel).Should().Equal(
            SceneChannel.Say, SceneChannel.PlaceChange, SceneChannel.Say);
        pending.Select(p => p.Entry.Id).Should().Equal(1, 2, 3);
        recorder.CurrentScene!.EntryCount.Should().Be(2);
        recorder.CurrentScene.StartedAt.Should().Be(T0);
        // Les PlaceChange sont exclus de Speakers.
        recorder.CurrentScene.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob@MondeB");
    }

    [Fact]
    public void Start_Promotion_PlaceRuleAppliesToRetainedEntriesOnly()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Bob, "jeté", T0, isLocal: false, gamePlace: "B");
        recorder.Capture(SceneChannel.Say, null, Alice, "retenu", T0.AddMinutes(1), isLocal: false, gamePlace: "C");

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true,
            ParticipantMode.Selected, [Alice], gamePlace: "A");

        // Seuls le message retenu et son PlaceChange sont promus ; celui de Bob est jeté avec le tampon.
        var pending = recorder.PeekPending();
        pending.Should().HaveCount(2);
        pending[0].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
        pending[0].Entry.Text.Should().Be("C");
        pending[1].Entry.Text.Should().Be("retenu");
        recorder.CurrentScene!.EntryCount.Should().Be(1);
    }

    [Fact]
    public void Start_GamePlaceNull_FirstMessageFixesLastPlaceSilently()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: null);

        recorder.Capture(SceneChannel.Say, null, Alice, "un", isLocal: false, gamePlace: "A");

        // Sans PlaceChange, le premier message initialise _lastGamePlace sans écriture.
        recorder.PeekPending().Should().ContainSingle();
        recorder.PeekPending()[0].Entry.Channel.Should().Be(SceneChannel.Say);

        recorder.Capture(SceneChannel.Say, null, Alice, "deux", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().HaveCount(3);
        recorder.PeekPending()[1].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
    }

    [Fact]
    public void Scene_PlaceModifiedByPlayer_DoesNotTriggerPlaceChange()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false, gamePlace: "A");

        // La détection compare le lieu du jeu, jamais Scene.Place modifiable par le joueur.
        recorder.UpdateCurrentScene(s => s.Place = "Ailleurs");

        recorder.Capture(SceneChannel.Say, null, Alice, "un", isLocal: false, gamePlace: "A");
        recorder.PeekPending().Should().ContainSingle();

        recorder.Capture(SceneChannel.Say, null, Alice, "deux", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().HaveCount(3);
        recorder.PeekPending()[1].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
        recorder.PeekPending()[1].Entry.Text.Should().Be("B");
    }


    [Fact]
    public void ResumeInterrupted_WithPlaceChange_LastGamePlaceFromLastPlaceChange()
    {
        var (recorder, _) = MakeRecorder();
        var scene = new Scene
        {
            Id = Guid.NewGuid(),
            Title = "Scène",
            Status = SceneStatus.Recording,
            StartedAt = T0,
            StartGamePlace = "A",
        };
        var entries = new[]
        {
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un"),
            new SceneEntry(2, T0.AddMinutes(1), SceneChannel.PlaceChange, null, null, "B"),
            new SceneEntry(3, T0.AddMinutes(1), SceneChannel.Say, null, Alice, "deux"),
        };

        recorder.ResumeInterrupted(scene, entries);

        // EntryCount exclut PlaceChange, mais le prochain Id compte toutes les entrées.
        recorder.CurrentScene!.EntryCount.Should().Be(2);

        // À la reprise, _lastGamePlace repart du dernier PlaceChange.
        recorder.Capture(SceneChannel.Say, null, Alice, "toujours B", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().ContainSingle();
        recorder.PeekPending()[0].Entry.Id.Should().Be(4);

        recorder.Capture(SceneChannel.Say, null, Alice, "en C", isLocal: false, gamePlace: "C");
        recorder.PeekPending().Should().HaveCount(3);
        recorder.PeekPending()[1].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
        recorder.PeekPending()[1].Entry.Text.Should().Be("C");
    }

    [Fact]
    public void ResumeInterrupted_WithoutPlaceChange_UsesStartGamePlace()
    {
        var (recorder, _) = MakeRecorder();
        var scene = new Scene
        {
            Id = Guid.NewGuid(),
            Title = "Scène",
            Status = SceneStatus.Recording,
            StartedAt = T0,
            StartGamePlace = "A",
        };
        var entries = new[] { new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un") };

        recorder.ResumeInterrupted(scene, entries);

        recorder.Capture(SceneChannel.Say, null, Alice, "toujours A", isLocal: false, gamePlace: "A");
        recorder.PeekPending().Should().ContainSingle();

        recorder.Capture(SceneChannel.Say, null, Alice, "en B", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().HaveCount(3);
        recorder.PeekPending()[1].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
    }

    [Fact]
    public void ResumeInterrupted_OldFile_FirstMessageFixesLastPlaceSilently()
    {
        var (recorder, _) = MakeRecorder();
        var scene = new Scene
        {
            Id = Guid.NewGuid(),
            Title = "Ancienne scène",
            Status = SceneStatus.Recording,
            StartedAt = T0,
            StartGamePlace = null,
        };
        var entries = new[] { new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un") };

        recorder.ResumeInterrupted(scene, entries);

        recorder.Capture(SceneChannel.Say, null, Alice, "deux", isLocal: false, gamePlace: "A");
        recorder.PeekPending().Should().ContainSingle();

        recorder.Capture(SceneChannel.Say, null, Alice, "trois", isLocal: false, gamePlace: "B");
        recorder.PeekPending().Should().HaveCount(3);
        recorder.PeekPending()[1].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
    }


    [Fact]
    public void PlaceChange_NeverInSpeakersNorOutOfSelection()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false,
            ParticipantMode.Selected, [], gamePlace: "A");

        recorder.Capture(SceneChannel.Say, null, Bob, "hors sélection", isLocal: false, gamePlace: "B");
        recorder.OutOfSelectionSpeakers.Select(s => s.Key).Should().Equal("Bob@MondeB");
        recorder.PendingCount.Should().Be(0);

        recorder.Capture(SceneChannel.Say, null, Local, "moi", isLocal: true, gamePlace: "B");

        recorder.PeekPending().Should().HaveCount(2);
        recorder.PeekPending()[0].Entry.Channel.Should().Be(SceneChannel.PlaceChange);
        recorder.CurrentScene!.Speakers.Select(s => s.Key).Should().Equal("Lia@MondeL");
        recorder.OutOfSelectionSpeakers.Select(s => s.Key).Should().Equal("Bob@MondeB");
    }
}
