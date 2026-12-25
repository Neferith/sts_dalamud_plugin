using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.UseCases;
using SceneLog.Repository;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.UseCases;

/// <summary>
/// Tests de UpdateSceneReadingUseCase (lot 6.2) : chemin scène active (mémoire + file),
/// chemin autre scène (flush, disque, revérifications, file, flush), courses,
/// sérialisation des modifications, entries.jsonl jamais modifié.
/// </summary>
public sealed class UpdateSceneReadingUseCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static SceneRecorder MakeRecorder() => new(new FakeTimeProvider(T0));

    private static Scene MakeScene(Guid id, SceneStatus status) => new()
    {
        Id = id,
        Title = "Scène",
        Status = status,
        StartedAt = T0,
        Speakers = [Alice, Bob],
    };

    // ---------------------------------------------------------------- Scène active

    [Fact]
    public async Task ExecuteAsync_ActiveScene_UpdatesMemoryThenEnqueues_WithoutDiskRead()
    {
        var recorder = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var repo = new RecordingSceneRepository();
        var useCase = new UpdateSceneReadingUseCase(repo, writeQueue, recorder);
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        var sceneId = recorder.ActiveSceneId!.Value;

        var updated = await useCase.ExecuteAsync(sceneId,
            s => SceneReadingModifiers.SetOverride(s, [1], EntryOverride.Hide));

        updated.Overrides.Should().ContainKey(1);
        recorder.CurrentScene!.Overrides.Should().ContainKey(1); // mémoire à jour
        writeQueue.Events.Should().Equal("Enqueue"); // pas de flush dans ce chemin
        repo.Calls.Should().NotContain(c => c.StartsWith("LoadScene")); // pas de lecture disque
    }

    // ---------------------------------------------------------------- Autre scène (disque)

    [Fact]
    public async Task ExecuteAsync_FinishedScene_UsesDiskPath_FlushLoadEnqueueFlush()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var writeQueue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = MakeRecorder();
        var id = Guid.NewGuid();
        repo.Scenes[id] = MakeScene(id, SceneStatus.Finished);
        var useCase = new UpdateSceneReadingUseCase(repo, writeQueue, recorder);

        var updated = await useCase.ExecuteAsync(id,
            s => SceneReadingModifiers.SetAlias(s, "Bob@MondeB", "Bobby"));

        trace.Should().Equal("Flush", $"LoadScene:{id}", "Enqueue", "Flush");
        updated.Aliases["Bob@MondeB"].Should().Be("Bobby");
        // Jamais d'écriture directe par le repository.
        repo.Calls.Should().NotContain(c => c.StartsWith("Save:"));
    }

    [Fact]
    public async Task ExecuteAsync_DeletedMeanwhile_ThrowsRefused()
    {
        var repo = new RecordingSceneRepository();
        var writeQueue = new FakeSceneWriteQueue();
        var recorder = MakeRecorder();
        var id = Guid.NewGuid(); // absent du repository
        var useCase = new UpdateSceneReadingUseCase(repo, writeQueue, recorder);

        var act = () => useCase.ExecuteAsync(id, s => SceneReadingModifiers.SetOverride(s, [1], EntryOverride.Hide));

        await act.Should().ThrowAsync<SceneRefusedException>();
        writeQueue.Events.Should().NotContain("Enqueue");
    }

    [Fact]
    public async Task ExecuteAsync_SceneWithPendingEntries_ThrowsRefused()
    {
        // Évite l'écrasement par la copie fraîche que le writer dépose après une écriture
        // d'entrées de cette scène.
        var recorder = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var repo = new RecordingSceneRepository();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "en file", isLocal: false);
        recorder.Stop(); // entrées toujours en file, scène plus active
        var sceneId = recorder.CurrentScene!.Id;
        repo.Scenes[sceneId] = MakeScene(sceneId, SceneStatus.Finished);
        var useCase = new UpdateSceneReadingUseCase(repo, writeQueue, recorder);

        var act = () => useCase.ExecuteAsync(sceneId, s => SceneReadingModifiers.SetOverride(s, [1], EntryOverride.Hide));

        await act.Should().ThrowAsync<SceneRefusedException>();
    }

    [Fact]
    public async Task ExecuteAsync_JustStoppedScene_ThenReread_Persists_AndEntriesByteIdentical()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var recorder = MakeRecorder();
        using var writer = new SceneWriter(repo, recorder, new FakeSceneLogLogger(), TimeSpan.FromHours(1));
        var useCase = new UpdateSceneReadingUseCase(repo, writer, recorder);

        // Scène démarrée puis arrêtée (« tout juste arrêtée »), avec une entrée.
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un", isLocal: false);
        recorder.Stop();
        await writer.FlushAsync();
        var sceneId = recorder.CurrentScene!.Id;
        var entriesPath = Path.Combine(temp.SceneDir(sceneId), "entries.jsonl");
        var bytesBefore = await File.ReadAllBytesAsync(entriesPath);

        await useCase.ExecuteAsync(sceneId, s => SceneReadingModifiers.SetOverride(s, [1], EntryOverride.Hide));

        // Relecture : la modification est persistée.
        var reloaded = await repo.LoadSceneAsync(sceneId);
        reloaded.Should().NotBeNull();
        reloaded!.Overrides.Should().ContainKey(1);
        // entries.jsonl n'est JAMAIS modifié : identique à l'octet près.
        var bytesAfter = await File.ReadAllBytesAsync(entriesPath);
        bytesAfter.Should().Equal(bytesBefore);
    }

    // ---------------------------------------------------------------- Sérialisation

    [Fact]
    public async Task ExecuteAsync_TwoSimultaneousModifications_BothConserved()
    {
        using var temp = new TempDirectory();
        var id = Guid.NewGuid();
        var repo = new SlowCopyRepository(MakeScene(id, SceneStatus.Finished), TimeSpan.FromMilliseconds(50));
        var recorder = MakeRecorder();
        using var writer = new SceneWriter(repo, recorder, new FakeSceneLogLogger(), TimeSpan.FromHours(1));
        var useCase = new UpdateSceneReadingUseCase(repo, writer, recorder);

        // Deux clics rapides : sans sérialisation, les deux lectures liraient le même
        // état et la dernière écriture écraserait la première modification.
        var t1 = useCase.ExecuteAsync(id, s => SceneReadingModifiers.SetOverride(s, [1], EntryOverride.Hide));
        var t2 = useCase.ExecuteAsync(id, s => SceneReadingModifiers.SetOverride(s, [2], EntryOverride.Hide));
        await Task.WhenAll(t1, t2);

        var final = await repo.LoadSceneAsync(id);
        final!.Overrides.Should().ContainKey(1);
        final.Overrides.Should().ContainKey(2);
    }

    /// <summary>
    /// Repository factice à copie profonde (aller-retour JSON) et lecture lente :
    /// éprouve la sérialisation des modifications lecture-modification-écriture.
    /// </summary>
    private sealed class SlowCopyRepository : ISceneRepository
    {
        private Scene _scene;
        private readonly TimeSpan _delay;

        public SlowCopyRepository(Scene scene, TimeSpan delay)
        {
            _scene = scene;
            _delay = delay;
        }

        private static Scene Copy(Scene scene)
            => System.Text.Json.JsonSerializer.Deserialize<Scene>(
                System.Text.Json.JsonSerializer.Serialize(scene))!;

        public async Task<Scene?> LoadSceneAsync(Guid sceneId)
        {
            await Task.Delay(_delay);
            return sceneId == _scene.Id ? Copy(_scene) : null;
        }

        public Task SaveSceneAsync(Scene scene)
        {
            _scene = Copy(scene);
            return Task.CompletedTask;
        }

        public Task<SceneLibrary> ListScenesAsync() => throw new NotSupportedException();
        public Task<SceneEntriesResult> LoadEntriesAsync(Guid sceneId) => throw new NotSupportedException();
        public Task<SceneEntriesPage> LoadEntriesPageAsync(Guid sceneId, long offset) => throw new NotSupportedException();
        public Task AppendEntriesAsync(Guid sceneId, IReadOnlyList<SceneEntry> entries) => throw new NotSupportedException();
        public Task DeleteSceneAsync(Guid sceneId) => throw new NotSupportedException();
    }
}
