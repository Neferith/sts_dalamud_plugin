using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.UseCases;

/// <summary>Tests des use cases de bibliothèque : renommage (titre + lieu) et suppression.</summary>
public sealed class LibraryUseCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    private static SceneRecorder MakeRecorder() => new(new FakeTimeProvider(T0));

    private static Scene MakeScene(Guid id, SceneStatus status = SceneStatus.Finished) => new()
    {
        Id = id,
        Title = "Ancien titre",
        Place = "Ancien lieu",
        Status = status,
        StartedAt = T0,
    };

    // ---------------------------------------------------------------- Renommage

    [Fact]
    public async Task Rename_FlushesThenReads_ThenEnqueuesViaQueue()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id);

        var useCase = new RenameSceneUseCase(repo, writeQueue, recorder);
        await useCase.ExecuteAsync(id, "Nouveau titre", "Nouvel lieu");

        // Flush d'abord, puis lecture, puis écriture via la file (jamais le repository directement).
        trace.Should().Equal("Flush", $"LoadScene:{id}", "Enqueue", "Flush");
        var enqueued = writeQueue.EnqueuedScenes.Should().ContainSingle().Which;
        enqueued.Title.Should().Be("Nouveau titre");
        enqueued.Place.Should().Be("Nouvel lieu");
        repo.Calls.Should().NotContain(c => c.StartsWith("Save:"));
    }

    [Fact]
    public async Task Rename_ActiveScene_RefusedBeforeAnyFlush()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder();
        recorder.Start("Active", "L", includeRecentBuffer: false);
        var id = recorder.CurrentScene!.Id;
        repo.Scenes[id] = recorder.CurrentScene!;

        var useCase = new RenameSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id, "X", "Y");

        // Refus synchrone, avant tout await : sa copie en mémoire écraserait la modification.
        // Message joueur sans identifiant (l'identifiant reste dans le log).
        var refusal = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        refusal.Message.Should().Be("Cette scène est en cours : arrête-la avant de la renommer.");
        refusal.Message.Should().NotContain(id.ToString());
        trace.Should().BeEmpty();
        writeQueue.EnqueuedScenes.Should().BeEmpty();
    }

    [Fact]
    public async Task Rename_SceneWithPendingEntries_RefusedAfterFlush()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace }; // flush factice : ne vide pas la file
        var recorder = MakeRecorder();
        recorder.Start("A", "L", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "pas encore écrit");
        var id = recorder.CurrentScene!.Id;
        recorder.Stop();
        repo.Scenes[id] = recorder.CurrentScene!;

        var useCase = new RenameSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id, "X", "Y");

        var refusal = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        refusal.Message.Should().NotContain(id.ToString());
        trace.Should().Equal("Flush", $"LoadScene:{id}");
        writeQueue.EnqueuedScenes.Should().BeEmpty();
    }

    [Fact]
    public async Task Rename_MissingScene_Throws()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();

        var useCase = new RenameSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id, "X", "Y");

        await act.Should().ThrowAsync<InvalidOperationException>();
        trace.Should().Equal("Flush", $"LoadScene:{id}");
    }

    [Fact]
    public async Task Rename_BecomesActiveDuringFlush_Refused()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Paused);

        // Effet concurrent simulé : la scène devient active pendant le flush.
        writeQueue.OnFlush = () => recorder.ResumeInterrupted(repo.Scenes[id], []);

        var useCase = new RenameSceneUseCase(repo, writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id, "X", "Y");

        await act.Should().ThrowAsync<InvalidOperationException>();
        writeQueue.EnqueuedScenes.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- Suppression

    [Fact]
    public async Task Delete_ActiveScene_RefusedBeforeDelegating()
    {
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        recorder.Start("Active", "L", includeRecentBuffer: false);
        var id = recorder.CurrentScene!.Id;

        var useCase = new DeleteSceneUseCase(writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id);

        var refusal = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        refusal.Message.Should().Be("Cette scène est en cours : arrête-la avant de la supprimer.");
        refusal.Message.Should().NotContain(id.ToString());
        writeQueue.DeletedScenes.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_SceneWithPendingEntries_RefusedBeforeDelegating()
    {
        var writeQueue = new FakeSceneWriteQueue(); // flush factice : ne vide pas la file
        var recorder = MakeRecorder();
        recorder.Start("A", "L", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "pas encore écrit");
        var id = recorder.CurrentScene!.Id;
        recorder.Stop();

        var useCase = new DeleteSceneUseCase(writeQueue, recorder);
        var act = () => useCase.ExecuteAsync(id);

        var refusal = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;
        refusal.Message.Should().NotContain(id.ToString());
        writeQueue.DeletedScenes.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_Success_DelegatesToWriteQueue()
    {
        var trace = new List<string>();
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder(); // idle, rien en attente
        var id = Guid.NewGuid();

        var useCase = new DeleteSceneUseCase(writeQueue, recorder);
        await useCase.ExecuteAsync(id);

        writeQueue.DeletedScenes.Should().ContainSingle().Which.Should().Be(id);
        trace.Should().Equal($"Delete:{id}");
    }
}
