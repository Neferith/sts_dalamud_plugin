using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.UseCases;

public sealed class SceneLifecycleUseCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    // Fuseau fixe UTC+1 pour tester la conversion en heure locale.
    private static readonly TimeZoneInfo TestTimeZone =
        TimeZoneInfo.CreateCustomTimeZone("Test UTC+1", TimeSpan.FromHours(1), "Test", "Test");

    private static (SceneRecorder Recorder, FakeTimeProvider Clock) MakeRecorder()
    {
        var clock = new FakeTimeProvider(T0);
        return (new SceneRecorder(clock), clock);
    }

    private static StartSceneUseCase MakeStart(SceneRecorder recorder, FakeSceneWriteQueue writeQueue, FakeTimeProvider clock)
        => new(recorder, writeQueue, clock, TestTimeZone);

    // ---------------------------------------------------------------- Démarrer

    [Fact]
    public async Task Start_ChangesStateSynchronously_ThenEnqueuesThenFlushes()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue { PendingFlush = new TaskCompletionSource() };
        var useCase = MakeStart(recorder, writeQueue, clock);

        var task = useCase.ExecuteAsync("Scène", "Ul'dah", includeRecentBuffer: false, new CleaningOptions());

        // Sans avoir attendu le flush : l'état a déjà changé, de façon synchrone.
        recorder.State.Should().Be(RecorderState.Recording);
        recorder.CurrentScene!.Title.Should().Be("Scène");
        recorder.CurrentScene.Place.Should().Be("Ul'dah");
        writeQueue.Events.Should().Equal("Enqueue", "Flush");
        writeQueue.EnqueuedScenes.Should().ContainSingle().Which.Id.Should().Be(recorder.CurrentScene!.Id);

        writeQueue.PendingFlush!.SetResult();
        await task;
    }

    [Fact]
    public void Start_WhenAlreadyRecording_ThrowsSynchronously_WithoutEnqueue()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);
        recorder.Start("A", "L", includeRecentBuffer: false);

        var act = new Action(() => _ = useCase.ExecuteAsync("B", "L", includeRecentBuffer: false, new CleaningOptions()));

        act.Should().Throw<InvalidOperationException>();
        writeQueue.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task Start_WithBufferInclusion_PromotesBufferedEntries()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);
        recorder.Capture(SceneChannel.Say, null, Alice, "avant", T0);

        await useCase.ExecuteAsync("Scène", "Ul'dah", includeRecentBuffer: true, new CleaningOptions());

        recorder.CurrentScene!.EntryCount.Should().Be(1);
        recorder.CurrentScene.StartedAt.Should().Be(T0);
    }

    [Fact]
    public async Task Start_CopiesCleaningOptions_LaterConfigChangesDoNotAffectScene()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);
        var defaults = new CleaningOptions { KeepRolls = true, CleanSimpleParentheses = false };

        await useCase.ExecuteAsync("Scène", "Ul'dah", includeRecentBuffer: false, defaults);

        // Modifier la configuration ensuite ne change pas la scène :
        defaults.KeepRolls = false;
        defaults.CleanSimpleParentheses = true;

        recorder.CurrentScene!.Cleaning.KeepRolls.Should().BeTrue();
        recorder.CurrentScene!.Cleaning.CleanSimpleParentheses.Should().BeFalse();
        recorder.CurrentScene!.Cleaning.Should().NotBeSameAs(defaults);
    }

    [Fact]
    public async Task Start_EmptyTitle_GeneratesDefaultTitleInLocalTime()
    {
        // 20:43 UTC un 22/12/2026 ; le fuseau de test est UTC+1 → 21:43 en heure locale.
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 20, 43, 0, TimeSpan.Zero));
        var recorder = new SceneRecorder(clock);
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new StartSceneUseCase(recorder, writeQueue, clock, TestTimeZone);

        await useCase.ExecuteAsync("", "Ul'dah", includeRecentBuffer: false, new CleaningOptions());

        recorder.CurrentScene!.Title.Should().Be("Scène du 22/12/2026 21:43");
    }

    [Fact]
    public async Task Start_WhitespaceTitle_GeneratesDefaultTitle()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);

        await useCase.ExecuteAsync("   ", "Ul'dah", includeRecentBuffer: false, new CleaningOptions());

        recorder.CurrentScene!.Title.Should().StartWith("Scène du ");
    }

    [Fact]
    public async Task Start_NonEmptyTitle_IsKeptVerbatim()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);

        await useCase.ExecuteAsync("Ma scène RP", "Ul'dah", includeRecentBuffer: false, new CleaningOptions());

        recorder.CurrentScene!.Title.Should().Be("Ma scène RP");
    }

    [Fact]
    public async Task Start_SelectedMode_SetsModeAndParticipants()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);
        var bob = new Speaker("Bob", "MondeB");

        await useCase.ExecuteAsync("Scène", "Ul'dah", includeRecentBuffer: false, new CleaningOptions(),
            ParticipantMode.Selected, [Alice, bob]);

        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Selected);
        recorder.CurrentScene.SelectedParticipants.Should().Equal(Alice, bob);
        // Les métadonnées mises en file portent aussi le choix (survie à un crash).
        writeQueue.EnqueuedScenes.Should().ContainSingle()
            .Which.ParticipantMode.Should().Be(ParticipantMode.Selected);
    }

    [Fact]
    public async Task Start_CopiesParticipantsList_LaterChangesDoNotAffectScene()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);
        var participants = new List<Speaker> { Alice };

        await useCase.ExecuteAsync("Scène", "Ul'dah", includeRecentBuffer: false, new CleaningOptions(),
            ParticipantMode.Selected, participants);
        participants.Add(new Speaker("Bob", "MondeB"));

        recorder.CurrentScene!.SelectedParticipants.Should().ContainSingle().Which.Should().Be(Alice);
    }

    [Fact]
    public async Task Start_DefaultMode_IsEveryoneWithEmptySelection()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);

        await useCase.ExecuteAsync("Scène", "Ul'dah", includeRecentBuffer: false, new CleaningOptions());

        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Everyone);
        recorder.CurrentScene.SelectedParticipants.Should().BeEmpty();
    }

    [Fact]
    public async Task Start_PassesGamePlace_ToSceneAndQueue()
    {
        var (recorder, clock) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = MakeStart(recorder, writeQueue, clock);

        await useCase.ExecuteAsync("Scène", "Ul'dah", includeRecentBuffer: false, new CleaningOptions(),
            gamePlace: "Ul'dah - Hall des marché");

        // StartGamePlace = lieu du JEU, distinct de Scene.Place (modifiable par le joueur).
        recorder.CurrentScene!.StartGamePlace.Should().Be("Ul'dah - Hall des marché");
        recorder.CurrentScene.Place.Should().Be("Ul'dah");
        writeQueue.EnqueuedScenes.Should().ContainSingle()
            .Which.StartGamePlace.Should().Be("Ul'dah - Hall des marché");
    }

    // ---------------------------------------------------------------- Pause

    [Fact]
    public async Task Pause_ChangesStateSynchronously_ThenEnqueuesThenFlushes()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue { PendingFlush = new TaskCompletionSource() };
        var useCase = new PauseSceneUseCase(recorder, writeQueue);
        recorder.Start("A", "L", includeRecentBuffer: false);

        var task = useCase.ExecuteAsync();

        recorder.State.Should().Be(RecorderState.Paused);
        recorder.CurrentScene!.Status.Should().Be(SceneStatus.Paused);
        writeQueue.Events.Should().Equal("Enqueue", "Flush");

        writeQueue.PendingFlush!.SetResult();
        await task;
    }

    [Fact]
    public void Pause_WhenIdle_ThrowsSynchronously()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new PauseSceneUseCase(recorder, writeQueue);

        var act = new Action(() => _ = useCase.ExecuteAsync());

        act.Should().Throw<InvalidOperationException>();
        writeQueue.Events.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- Reprendre (pause)

    [Fact]
    public async Task Resume_FromPaused_ChangesStateSynchronously_ThenEnqueuesThenFlushes()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue { PendingFlush = new TaskCompletionSource() };
        var useCase = new ResumeSceneUseCase(recorder, writeQueue);
        recorder.Start("A", "L", includeRecentBuffer: false);
        recorder.Pause();

        var task = useCase.ExecuteAsync();

        recorder.State.Should().Be(RecorderState.Recording);
        writeQueue.Events.Should().Equal("Enqueue", "Flush");

        writeQueue.PendingFlush!.SetResult();
        await task;
    }

    [Fact]
    public void Resume_WhenRecording_ThrowsSynchronously()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new ResumeSceneUseCase(recorder, writeQueue);
        recorder.Start("A", "L", includeRecentBuffer: false);

        var act = new Action(() => _ = useCase.ExecuteAsync());

        act.Should().Throw<InvalidOperationException>();
    }

    // ---------------------------------------------------------------- Arrêter

    [Fact]
    public async Task Stop_SetsFinishedSynchronously_ThenEnqueuesThenFlushes()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue { PendingFlush = new TaskCompletionSource() };
        var useCase = new StopSceneUseCase(recorder, writeQueue);
        recorder.Start("A", "L", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un");

        var task = useCase.ExecuteAsync();

        recorder.State.Should().Be(RecorderState.Idle);
        recorder.CurrentScene!.Status.Should().Be(SceneStatus.Finished);
        recorder.CurrentScene.EndedAt.Should().NotBeNull();
        writeQueue.Events.Should().Equal("Enqueue", "Flush");
        writeQueue.EnqueuedScenes.Should().ContainSingle().Which.Status.Should().Be(SceneStatus.Finished);

        writeQueue.PendingFlush!.SetResult();
        await task;
    }

    [Fact]
    public void Stop_WhenIdle_ThrowsSynchronously()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new StopSceneUseCase(recorder, writeQueue);

        var act = new Action(() => _ = useCase.ExecuteAsync());

        act.Should().Throw<InvalidOperationException>();
        writeQueue.Events.Should().BeEmpty();
    }
}
