using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.UseCases;

public sealed class InterruptedScenesUseCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", null);

    private static SceneRecorder MakeRecorder() => new(new FakeTimeProvider(T0));

    private static Scene MakeScene(Guid id, SceneStatus status) => new()
    {
        Id = id,
        Title = "Scène",
        Status = status,
        StartedAt = T0,
    };

    // ---------------------------------------------------------------- Lister les scènes interrompues

    [Fact]
    public async Task List_ReturnsNonFinished_ExcludingActiveScene()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var finished = MakeScene(Guid.NewGuid(), SceneStatus.Finished);
        var interrupted = MakeScene(Guid.NewGuid(), SceneStatus.Recording);
        var paused = MakeScene(Guid.NewGuid(), SceneStatus.Paused);
        repo.Scenes[finished.Id] = finished;
        repo.Scenes[interrupted.Id] = interrupted;
        repo.Scenes[paused.Id] = paused;

        var recorder = MakeRecorder();
        recorder.Start("Active", "L", includeRecentBuffer: false);
        var activeId = recorder.CurrentScene!.Id;
        repo.Scenes[activeId] = recorder.CurrentScene!; // active aussi sur disque

        var useCase = new ListInterruptedScenesUseCase(repo, recorder);
        var result = await useCase.ExecuteAsync();

        result.Select(s => s.Id).Should().BeEquivalentTo(new[] { interrupted.Id, paused.Id });
    }

    [Fact]
    public async Task List_WhenRecorderIdle_KeepsAllNonFinished()
    {
        var repo = new RecordingSceneRepository();
        var interrupted = MakeScene(Guid.NewGuid(), SceneStatus.Recording);
        repo.Scenes[interrupted.Id] = interrupted;
        var recorder = MakeRecorder(); // idle

        var useCase = new ListInterruptedScenesUseCase(repo, recorder);
        var result = await useCase.ExecuteAsync();

        result.Should().ContainSingle().Which.Id.Should().Be(interrupted.Id);
    }

    // ---------------------------------------------------------------- Reprendre une scène interrompue

    [Fact]
    public async Task ResumeInterrupted_FlushesFirst_ThenReads_ThenResumes()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Paused);
        repo.Entries[id] =
        [
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un"),
            new SceneEntry(2, T0, SceneChannel.Say, null, Bob, "deux"),
        ];

        var useCase = new ResumeInterruptedSceneUseCase(recorder, writeQueue, repo);
        await useCase.ExecuteAsync(id);

        // Flush d'abord, puis lecture, puis enqueue + flush.
        trace.Should().Equal(
            "Flush",
            $"LoadScene:{id}",
            $"LoadEntries:{id}",
            "Enqueue",
            "Flush");

        recorder.State.Should().Be(RecorderState.Recording);
        recorder.ActiveSceneId.Should().Be(id);
        recorder.CurrentScene!.EntryCount.Should().Be(2);
        recorder.Capture(SceneChannel.Say, null, Alice, "trois");
        recorder.PeekPending().Should().ContainSingle().Which.Entry.Id.Should().Be(3);
    }

    [Fact]
    public async Task ResumeInterrupted_FinishedScene_Refused()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Finished);

        var useCase = new ResumeInterruptedSceneUseCase(recorder, writeQueue, repo);
        var act = () => useCase.ExecuteAsync(id);

        await act.Should().ThrowAsync<InvalidOperationException>();
        recorder.State.Should().Be(RecorderState.Idle);
    }

    [Fact]
    public async Task ResumeInterrupted_WithEntriesStillPending_RefusedToAvoidDuplicateIds()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue(); // flush factice : ne vide pas la file
        var recorder = MakeRecorder();

        // Des entrées de CETTE scène sont encore en attente d'écriture.
        recorder.Start("A", "L", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "pas encore écrit");
        var sceneId = recorder.CurrentScene!.Id;
        recorder.Stop();
        recorder.ActiveSceneId.Should().BeNull();
        repo.Scenes[sceneId] = MakeScene(sceneId, SceneStatus.Recording);

        var useCase = new ResumeInterruptedSceneUseCase(recorder, writeQueue, repo);
        var act = () => useCase.ExecuteAsync(sceneId);

        await act.Should().ThrowAsync<InvalidOperationException>();
        recorder.State.Should().Be(RecorderState.Idle);
    }

    [Fact]
    public async Task ResumeInterrupted_MissingScene_Throws()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        var useCase = new ResumeInterruptedSceneUseCase(recorder, writeQueue, repo);

        var act = () => useCase.ExecuteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // ---------------------------------------------------------------- Terminer une scène interrompue

    [Fact]
    public async Task FinishInterrupted_FlushesFirst_ThenReads_ThenWritesViaQueue()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Recording);
        repo.Entries[id] =
        [
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un"),
            new SceneEntry(2, T0.AddMinutes(5), SceneChannel.Say, null, Bob, "deux"),
            new SceneEntry(3, T0.AddMinutes(10), SceneChannel.Say, null, Alice, "trois"),
        ];

        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);
        await useCase.ExecuteAsync(id);

        trace.Should().Equal(
            "Flush",
            $"LoadScene:{id}",
            $"LoadEntries:{id}",
            "Enqueue",
            "Flush");

        var enqueued = writeQueue.EnqueuedScenes.Should().ContainSingle().Which;
        enqueued.Id.Should().Be(id);
        enqueued.Status.Should().Be(SceneStatus.Finished);
        enqueued.EndedAt.Should().Be(T0.AddMinutes(10));
        enqueued.EntryCount.Should().Be(3);
        enqueued.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob");

        // Écrit via la file, jamais directement par le repository :
        repo.Calls.Should().NotContain(c => c.StartsWith("Save:"));
    }

    [Fact]
    public async Task FinishInterrupted_EntryCountExcludesPlaceChange()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Recording);
        repo.Entries[id] =
        [
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un"),
            new SceneEntry(2, T0.AddMinutes(5), SceneChannel.PlaceChange, null, null, "B"),
            new SceneEntry(3, T0.AddMinutes(5), SceneChannel.Say, null, Bob, "deux"),
        ];

        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);
        await useCase.ExecuteAsync(id);

        var enqueued = writeQueue.EnqueuedScenes.Should().ContainSingle().Which;
        // EntryCount ne compte jamais les PlaceChange ; EndedAt = dernière entrée.
        enqueued.EntryCount.Should().Be(2);
        enqueued.EndedAt.Should().Be(T0.AddMinutes(5));
        enqueued.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob");
    }

    [Fact]
    public async Task FinishInterrupted_FinishedScene_Refused()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Finished);

        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id);

        await act.Should().ThrowAsync<InvalidOperationException>();
        writeQueue.EnqueuedScenes.Should().BeEmpty();
    }

    [Fact]
    public async Task FinishInterrupted_WithEntriesStillPending_Refused()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue(); // flush factice : ne vide pas la file
        var recorder = MakeRecorder();

        recorder.Start("A", "L", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "pas encore écrit");
        var sceneId = recorder.CurrentScene!.Id;
        recorder.Stop();
        repo.Scenes[sceneId] = MakeScene(sceneId, SceneStatus.Recording);

        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(sceneId);

        await act.Should().ThrowAsync<InvalidOperationException>();
        writeQueue.EnqueuedScenes.Should().BeEmpty();
    }

    [Fact]
    public async Task FinishInterrupted_BecomesActiveBeforeEnqueue_RefusedAgain()
    {
        var repo = new RecordingSceneRepository();
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        var scene = MakeScene(id, SceneStatus.Paused);
        repo.Scenes[id] = scene;
        repo.Entries[id] = [new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un")];

        // Pendant le flush initial, la scène redevient active (reprise concurrente).
        var writeQueue = new FakeSceneWriteQueue();
        var firstFlush = true;
        writeQueue.OnFlush = () =>
        {
            if (firstFlush)
            {
                firstFlush = false;
                recorder.ResumeInterrupted(scene, []);
            }
        };

        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id);

        await act.Should().ThrowAsync<InvalidOperationException>();
        writeQueue.EnqueuedScenes.Should().BeEmpty();
    }

    [Fact]
    public async Task FinishInterrupted_WithoutEntries_EndedAtEqualsStartedAt()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Paused);
        repo.Entries[id] = [];

        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);
        await useCase.ExecuteAsync(id);

        var enqueued = writeQueue.EnqueuedScenes.Should().ContainSingle().Which;
        enqueued.EndedAt.Should().Be(T0);
        enqueued.EntryCount.Should().Be(0);
        enqueued.Speakers.Should().BeEmpty();
    }

    [Fact]
    public async Task FinishInterrupted_ActiveScene_Refused()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        recorder.Start("Active", "L", includeRecentBuffer: false);
        var activeId = recorder.CurrentScene!.Id;
        repo.Scenes[activeId] = recorder.CurrentScene!;

        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(activeId);

        await act.Should().ThrowAsync<InvalidOperationException>();
        writeQueue.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task FinishInterrupted_MissingScene_Throws()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        var useCase = new FinishInterruptedSceneUseCase(repo, writeQueue, recorder);

        var act = () => useCase.ExecuteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
