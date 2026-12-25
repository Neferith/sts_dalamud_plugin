using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Capture;

public sealed class SceneRecorderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);

    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", null);

    private static (SceneRecorder Recorder, FakeTimeProvider Clock) MakeRecorder(int bufferMinutes = 10, int maxBufferEntries = 2000)
    {
        var clock = new FakeTimeProvider(T0);
        return (new SceneRecorder(clock, bufferMinutes, maxBufferEntries), clock);
    }

    // ---------------------------------------------------------------- Transitions

    [Fact]
    public void InitialState_IsIdle()
    {
        var (recorder, _) = MakeRecorder();

        recorder.State.Should().Be(RecorderState.Idle);
        recorder.CurrentScene.Should().BeNull();
    }

    [Fact]
    public void Start_FromIdle_MovesToRecording()
    {
        var (recorder, _) = MakeRecorder();

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.State.Should().Be(RecorderState.Recording);
        recorder.CurrentScene.Should().NotBeNull();
        recorder.CurrentScene!.Status.Should().Be(SceneStatus.Recording);
        recorder.CurrentScene.Title.Should().Be("Scène");
        recorder.CurrentScene.Place.Should().Be("Ul'dah");
    }

    [Fact]
    public void Start_WhenAlreadyRecording_Throws()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        var act = () => recorder.Start("Autre", "Ailleurs", includeRecentBuffer: false);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Pause_FromRecording_MovesToPaused()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.Pause();

        recorder.State.Should().Be(RecorderState.Paused);
        recorder.CurrentScene!.Status.Should().Be(SceneStatus.Paused);
    }

    [Fact]
    public void Pause_FromIdle_Throws()
    {
        var (recorder, _) = MakeRecorder();

        var act = () => recorder.Pause();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Resume_FromPaused_MovesToRecording()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Pause();

        recorder.Resume();

        recorder.State.Should().Be(RecorderState.Recording);
        recorder.CurrentScene!.Status.Should().Be(SceneStatus.Recording);
    }

    [Fact]
    public void Resume_FromRecording_Throws()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        var act = () => recorder.Resume();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Stop_FromRecording_MovesToIdleAndMarksFinished()
    {
        var (recorder, clock) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        clock.Advance(TimeSpan.FromMinutes(5));

        recorder.Stop();

        recorder.State.Should().Be(RecorderState.Idle);
        recorder.CurrentScene!.Status.Should().Be(SceneStatus.Finished);
        recorder.CurrentScene.EndedAt.Should().Be(T0.AddMinutes(5));
    }

    [Fact]
    public void Stop_FromPaused_MovesToIdle()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Pause();

        recorder.Stop();

        recorder.State.Should().Be(RecorderState.Idle);
        recorder.CurrentScene!.Status.Should().Be(SceneStatus.Finished);
    }

    [Fact]
    public void Stop_FromIdle_Throws()
    {
        var (recorder, _) = MakeRecorder();

        var act = () => recorder.Stop();

        act.Should().Throw<InvalidOperationException>();
    }

    // ---------------------------------------------------------------- Capture en enregistrement

    [Fact]
    public void Capture_WhenRecording_AssignsContinuousIds()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.Capture(SceneChannel.Say, null, Alice, "un");
        recorder.Capture(SceneChannel.Say, null, Bob, "deux");
        recorder.Capture(SceneChannel.Emote, null, Alice, "trois");

        var pending = recorder.PeekPending();
        pending.Select(p => p.Entry.Id).Should().Equal(1, 2, 3);
        pending.Select(p => p.Entry.Text).Should().Equal("un", "deux", "trois");
    }

    [Fact]
    public void Capture_WhenRecording_UpdatesEntryCountAndSpeakers()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.Capture(SceneChannel.Say, null, Alice, "un");
        recorder.Capture(SceneChannel.Say, null, Alice, "deux");
        recorder.Capture(SceneChannel.Say, null, Bob, "trois");
        recorder.Capture(SceneChannel.Random, null, null, "random");

        recorder.CurrentScene!.EntryCount.Should().Be(4);
        recorder.CurrentScene.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob");
    }

    [Fact]
    public void Capture_SanitizesText_AndPreservesAccentsAndApostrophes()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.Capture(SceneChannel.Say, null, Alice, "L'été\uE000  à   l'aube");

        var pending = recorder.PeekPending();
        pending.Should().ContainSingle().Which.Entry.Text.Should().Be("L'été à l'aube");
    }

    [Fact]
    public void Capture_EmptyAfterSanitize_IsNotRecorded()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.Capture(SceneChannel.Say, null, Alice, "\uE000\uE001   ");

        recorder.PendingCount.Should().Be(0);
        recorder.CurrentScene!.EntryCount.Should().Be(0);
    }

    // ---------------------------------------------------------------- File d'écriture : Peek / Acknowledge

    [Fact]
    public void PeekPending_WithoutAcknowledge_RemovesNothing()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        var first = recorder.PeekPending();
        var second = recorder.PeekPending();

        first.Should().HaveCount(1);
        second.Should().HaveCount(1);
        recorder.PendingCount.Should().Be(1);
    }

    [Fact]
    public void AcknowledgePending_RemovesFirstEntriesOnly()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un");
        recorder.Capture(SceneChannel.Say, null, Alice, "deux");
        recorder.Capture(SceneChannel.Say, null, Alice, "trois");

        recorder.AcknowledgePending(2);

        recorder.PendingCount.Should().Be(1);
        recorder.PeekPending().Should().ContainSingle().Which.Entry.Text.Should().Be("trois");
    }

    [Fact]
    public void AcknowledgePending_NegativeCount_Throws()
    {
        var (recorder, _) = MakeRecorder();

        var act = () => recorder.AcknowledgePending(-1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AcknowledgePending_TooLargeCount_Throws()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        var act = () => recorder.AcknowledgePending(2);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Capture_BetweenPeekAndAcknowledge_IsPreserved()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        recorder.PeekPending().Should().HaveCount(1);

        recorder.Capture(SceneChannel.Say, null, Alice, "deux");
        recorder.AcknowledgePending(1);

        recorder.PendingCount.Should().Be(1);
        recorder.PeekPending().Should().ContainSingle().Which.Entry.Text.Should().Be("deux");
    }

    [Fact]
    public void Stop_ThenStart_WithoutWriting_KeepsAllPendingEntriesWithTheirSceneId()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène A", "Lieu A", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        recorder.Capture(SceneChannel.Say, null, Alice, "A2");
        var sceneAId = recorder.CurrentScene!.Id;
        recorder.Stop();

        recorder.Start("Scène B", "Lieu B", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "B1");
        var sceneBId = recorder.CurrentScene!.Id;

        var pending = recorder.PeekPending();
        pending.Should().HaveCount(3);
        pending[0].SceneId.Should().Be(sceneAId);
        pending[0].Entry.Text.Should().Be("A1");
        pending[1].SceneId.Should().Be(sceneAId);
        pending[1].Entry.Text.Should().Be("A2");
        pending[2].SceneId.Should().Be(sceneBId);
        pending[2].Entry.Text.Should().Be("B1");
    }

    [Fact]
    public void PendingSceneIds_Distincts_PuisRetiresApresAcknowledgePending()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène A", "Lieu A", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        recorder.Capture(SceneChannel.Say, null, Alice, "A2");
        var sceneAId = recorder.CurrentScene!.Id;
        recorder.Stop();
        recorder.Start("Scène B", "Lieu B", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "B1");
        var sceneBId = recorder.CurrentScene!.Id;

        recorder.PendingSceneIds.Should().BeEquivalentTo(new[] { sceneAId, sceneBId });

        recorder.AcknowledgePending(2);
        recorder.PendingSceneIds.Should().ContainSingle().Which.Should().Be(sceneBId);

        recorder.AcknowledgePending(1);
        recorder.PendingSceneIds.Should().BeEmpty();
    }

    [Fact]
    public void ResumeInterrupted_DoesNotClearPendingEntries()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        var sceneAId = recorder.CurrentScene!.Id;
        recorder.Stop();

        var sceneB = new Scene { Id = Guid.NewGuid(), Title = "Reprise", Status = SceneStatus.Recording, StartedAt = T0 };
        recorder.ResumeInterrupted(sceneB, []);

        var pending = recorder.PeekPending();
        pending.Should().ContainSingle();
        pending[0].SceneId.Should().Be(sceneAId);
        pending[0].Entry.Text.Should().Be("A1");
    }

    // ---------------------------------------------------------------- CurrentScene : copie profonde

    [Fact]
    public void CurrentScene_MutatingReturnedCopy_DoesNotAffectInternalScene()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Original", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        var copy = recorder.CurrentScene!;
        copy.Title = "Modifié";
        copy.Speakers.Add(new Speaker("Intrus", null));
        copy.ExcludedSpeakers.Add("X");
        copy.ExcludedChannels.Add(SceneChannel.Party);
        copy.Aliases["k"] = "v";
        copy.Overrides[1] = EntryOverride.Hide;
        copy.Cleaning.KeepRolls = false;
        copy.EntryCount = 999;

        var fresh = recorder.CurrentScene!;
        fresh.Title.Should().Be("Original");
        fresh.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA");
        fresh.ExcludedSpeakers.Should().BeEmpty();
        fresh.ExcludedChannels.Should().BeEmpty();
        fresh.Aliases.Should().BeEmpty();
        fresh.Overrides.Should().BeEmpty();
        fresh.Cleaning.KeepRolls.Should().BeTrue();
        fresh.EntryCount.Should().Be(1);
    }

    [Fact]
    public void CurrentScene_CopiesExcludedChannels_DeepCopy()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Lieu", includeRecentBuffer: false);
        recorder.UpdateCurrentScene(s => s.ExcludedChannels.Add(SceneChannel.Party));

        var copy = recorder.CurrentScene!;
        copy.ExcludedChannels.Should().BeEquivalentTo(new[] { SceneChannel.Party });

        copy.ExcludedChannels.Clear();
        recorder.CurrentScene!.ExcludedChannels.Should().BeEquivalentTo(new[] { SceneChannel.Party });
    }

    [Fact]
    public void UpdateCurrentScene_AppliesChangesToInternalScene()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Original", "Lieu", includeRecentBuffer: false);

        recorder.UpdateCurrentScene(s =>
        {
            s.Title = "Nouveau titre";
            s.Place = "Nouveau lieu";
            s.Cleaning.KeepRolls = false;
        });

        var scene = recorder.CurrentScene!;
        scene.Title.Should().Be("Nouveau titre");
        scene.Place.Should().Be("Nouveau lieu");
        scene.Cleaning.KeepRolls.Should().BeFalse();
    }

    [Fact]
    public void UpdateCurrentScene_WithoutScene_Throws()
    {
        var (recorder, _) = MakeRecorder();

        var act = () => recorder.UpdateCurrentScene(_ => { });

        act.Should().Throw<InvalidOperationException>();
    }

    // ---------------------------------------------------------------- SetBufferMinutes

    [Fact]
    public void SetBufferMinutes_OutOfRange_Throws()
    {
        var (recorder, _) = MakeRecorder();

        var negative = () => recorder.SetBufferMinutes(-1);
        var tooHigh = () => recorder.SetBufferMinutes(61);

        negative.Should().Throw<ArgumentOutOfRangeException>();
        tooHigh.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SetBufferMinutes_PurgesImmediately()
    {
        var (recorder, clock) = MakeRecorder(bufferMinutes: 60);
        recorder.Capture(SceneChannel.Say, null, Alice, "vieux", T0);
        clock.Advance(TimeSpan.FromMinutes(30));

        recorder.SetBufferMinutes(10);

        recorder.BufferedCount.Should().Be(0);
    }

    [Fact]
    public void SetBufferMinutes_Zero_ClearsBufferAndDisablesIt()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "un");
        recorder.Capture(SceneChannel.Say, null, Alice, "deux");

        recorder.SetBufferMinutes(0);

        recorder.BufferedCount.Should().Be(0);
        recorder.Capture(SceneChannel.Say, null, Alice, "trois");
        recorder.BufferedCount.Should().Be(0);
    }

    // ---------------------------------------------------------------- Tampon (Idle)

    [Fact]
    public void Capture_WhenIdle_GoesToBufferNotToPending()
    {
        var (recorder, _) = MakeRecorder();

        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        recorder.BufferedCount.Should().Be(1);
        recorder.PendingCount.Should().Be(0);
    }

    [Fact]
    public void Capture_WhenIdle_BufferDisabled_DoesNotBuffer()
    {
        var (recorder, _) = MakeRecorder(bufferMinutes: 0);

        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        recorder.BufferedCount.Should().Be(0);
    }

    [Fact]
    public void Buffer_IsLimitedByDuration()
    {
        var (recorder, clock) = MakeRecorder(bufferMinutes: 10);
        recorder.Capture(SceneChannel.Say, null, Alice, "trop vieux", T0);

        clock.Advance(TimeSpan.FromMinutes(11));
        recorder.Capture(SceneChannel.Say, null, Alice, "récent");

        recorder.BufferedCount.Should().Be(1);
    }

    [Fact]
    public void Buffer_ReadsAfterExpiration_ExcludeExpiredEntries()
    {
        var (recorder, clock) = MakeRecorder(bufferMinutes: 10);
        recorder.Capture(SceneChannel.Say, null, Alice, "expiré");
        clock.Advance(TimeSpan.FromMinutes(11));

        recorder.RecentBufferSpeakers.Should().BeEmpty();
        recorder.BufferedCount.Should().Be(0);
    }

    [Fact]
    public void Buffer_Reads_WithExpiredAndRecentEntries_CountOnlyRecentEntries()
    {
        var (recorder, clock) = MakeRecorder(bufferMinutes: 10);
        recorder.Capture(SceneChannel.Say, null, Alice, "expiré", T0);
        recorder.Capture(SceneChannel.Say, null, Bob, "récent", T0.AddMinutes(5));
        clock.Advance(TimeSpan.FromMinutes(11));

        recorder.RecentBufferSpeakers.Select(s => s.Key).Should().Equal("Bob");
        recorder.BufferedCount.Should().Be(1);
    }

    [Fact]
    public void BufferedCount_JustBeforeStart_MatchesPromotedEntriesInEveryoneMode()
    {
        var (recorder, clock) = MakeRecorder(bufferMinutes: 10);
        recorder.Capture(SceneChannel.Say, null, Alice, "expiré", T0);
        recorder.Capture(SceneChannel.Say, null, Bob, "récent", T0.AddMinutes(5));
        clock.Advance(TimeSpan.FromMinutes(11));

        var announcedCount = recorder.BufferedCount;
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true, ParticipantMode.Everyone);

        recorder.PendingCount.Should().Be(announcedCount);
        announcedCount.Should().Be(1);
        recorder.PeekPending().Should().ContainSingle().Which.Entry.Text.Should().Be("récent");
    }

    [Fact]
    public void Buffer_IsLimitedByCount()
    {
        var (recorder, _) = MakeRecorder(maxBufferEntries: 3);

        for (var i = 1; i <= 5; i++)
            recorder.Capture(SceneChannel.Say, null, Alice, $"message {i}");

        recorder.BufferedCount.Should().Be(3);
    }

    [Fact]
    public void Buffer_KeepsMostRecentEntriesWhenFull()
    {
        var (recorder, _) = MakeRecorder(maxBufferEntries: 3);
        for (var i = 1; i <= 5; i++)
            recorder.Capture(SceneChannel.Say, null, Alice, $"message {i}");

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true);

        var pending = recorder.PeekPending();
        pending.Select(p => p.Entry.Text).Should().Equal("message 3", "message 4", "message 5");
    }

    // ---------------------------------------------------------------- Démarrage avec / sans inclusion

    [Fact]
    public void Start_WithBufferInclusion_PromotesBufferAndSetsStartedAtToFirstEntry()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "un", T0);
        recorder.Capture(SceneChannel.Say, null, Bob, "deux", T0.AddMinutes(1));

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true);

        recorder.BufferedCount.Should().Be(0);
        var pending = recorder.PeekPending();
        pending.Select(p => p.Entry.Id).Should().Equal(1, 2);
        pending.Select(p => p.Entry.Text).Should().Equal("un", "deux");
        recorder.CurrentScene!.StartedAt.Should().Be(T0);
        recorder.CurrentScene.EntryCount.Should().Be(2);
        recorder.CurrentScene.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob");
    }

    [Fact]
    public void Start_WithoutBufferInclusion_ClearsBufferAndStartsEmpty()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.BufferedCount.Should().Be(0);
        recorder.PendingCount.Should().Be(0);
        recorder.CurrentScene!.EntryCount.Should().Be(0);
        recorder.CurrentScene.StartedAt.Should().Be(T0);
    }

    [Fact]
    public void Start_WithInclusion_DoesNotPromoteExpiredEntries()
    {
        var (recorder, clock) = MakeRecorder(bufferMinutes: 10);
        recorder.Capture(SceneChannel.Say, null, Alice, "trop vieux", T0);
        clock.Advance(TimeSpan.FromMinutes(11));

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true);

        recorder.PendingCount.Should().Be(0);
        recorder.BufferedCount.Should().Be(0);
        recorder.CurrentScene!.EntryCount.Should().Be(0);
    }

    // ---------------------------------------------------------------- Pause

    [Fact]
    public void Capture_WhenPaused_IsIgnored()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Pause();

        recorder.Capture(SceneChannel.Say, null, Alice, "pendant la pause");

        recorder.PendingCount.Should().Be(0);
        recorder.BufferedCount.Should().Be(0);
        recorder.CurrentScene!.EntryCount.Should().Be(0);
    }

    // ---------------------------------------------------------------- Reprise après crash

    [Fact]
    public void ResumeInterrupted_NextIdIsMaxPlusOne()
    {
        var (recorder, _) = MakeRecorder();
        var existing = new List<SceneEntry>
        {
            new(1, T0, SceneChannel.Say, null, Alice, "un"),
            new(2, T0, SceneChannel.Say, null, Bob, "deux"),
            new(3, T0, SceneChannel.Say, null, Alice, "trois"),
        };
        var scene = new Scene { Id = Guid.NewGuid(), Title = "Reprise", Status = SceneStatus.Recording, StartedAt = T0 };

        recorder.ResumeInterrupted(scene, existing);
        recorder.Capture(SceneChannel.Say, null, Alice, "quatre");

        var pending = recorder.PeekPending();
        pending.Should().ContainSingle().Which.Entry.Id.Should().Be(4);
    }

    [Fact]
    public void ResumeInterrupted_RecomputesEntryCountAndSpeakers()
    {
        var (recorder, _) = MakeRecorder();
        var existing = new List<SceneEntry>
        {
            new(1, T0, SceneChannel.Say, null, Alice, "un"),
            new(2, T0, SceneChannel.Say, null, Bob, "deux"),
            new(3, T0, SceneChannel.Say, null, Alice, "trois"),
        };
        var scene = new Scene { Id = Guid.NewGuid(), Title = "Reprise", Status = SceneStatus.Paused, StartedAt = T0 };

        recorder.ResumeInterrupted(scene, existing);

        recorder.State.Should().Be(RecorderState.Recording);
        recorder.CurrentScene!.EntryCount.Should().Be(3);
        recorder.CurrentScene.Status.Should().Be(SceneStatus.Recording);
        recorder.CurrentScene.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob");
        recorder.CurrentScene.StartedAt.Should().Be(T0);
    }

    [Fact]
    public void ResumeInterrupted_WithNoExistingEntries_StartsAtIdOne()
    {
        var (recorder, _) = MakeRecorder();
        var scene = new Scene { Id = Guid.NewGuid(), Title = "Reprise", Status = SceneStatus.Recording, StartedAt = T0 };

        recorder.ResumeInterrupted(scene, []);
        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        recorder.PeekPending().Should().ContainSingle().Which.Entry.Id.Should().Be(1);
    }

    [Fact]
    public void ResumeInterrupted_CopiesScene_ExternalAndInternalMutationsAreIsolated()
    {
        var (recorder, _) = MakeRecorder();
        var scene = new Scene { Id = Guid.NewGuid(), Title = "Original", Status = SceneStatus.Paused, StartedAt = T0 };

        recorder.ResumeInterrupted(scene, []);

        // Modifier l'objet passé en paramètre ne change pas la scène interne.
        scene.Title = "Modifié dehors";
        scene.Speakers.Add(new Speaker("Intrus", null));
        recorder.CurrentScene!.Title.Should().Be("Original");
        recorder.CurrentScene!.Speakers.Should().BeEmpty();

        // Inversement, modifier la scène interne ne change pas l'objet passé.
        recorder.UpdateCurrentScene(s => s.Title = "Modifié dedans");
        scene.Title.Should().Be("Modifié dehors");
    }

    [Fact]
    public void ActiveSceneId_NullWhenIdle_ThenSetWhenRecording_ThenNullAfterStop()
    {
        var (recorder, _) = MakeRecorder();
        recorder.ActiveSceneId.Should().BeNull();

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.ActiveSceneId.Should().Be(recorder.CurrentScene!.Id);

        recorder.Stop();
        recorder.ActiveSceneId.Should().BeNull();
    }

    [Fact]
    public void ResumeInterrupted_WhenNotIdle_Throws()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        var scene = new Scene { Id = Guid.NewGuid(), Status = SceneStatus.Recording };

        var act = () => recorder.ResumeInterrupted(scene, []);

        act.Should().Throw<InvalidOperationException>();
    }
}
