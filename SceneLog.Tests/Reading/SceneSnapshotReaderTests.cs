using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Reading;

/// <summary>
/// Tests du lecteur partagé (lot 7.2) : scène active avec entrées en file,
/// scène arrêtée (flush puis disque), scène supprimée, offset transmis.
/// </summary>
public sealed class SceneSnapshotReaderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Aria = new("Aria Volte", "Ragnarok");

    private static SceneEntry E(int id, string text = "ligne") => new(
        id, new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero).AddSeconds(id),
        SceneChannel.Say, null, Aria, text);

    [Fact]
    public async Task SceneActive_WithPendingEntries_MemoryMetadataAndPendingReturned()
    {
        var repo = new RecordingSceneRepository();
        var queue = new FakeSceneWriteQueue();
        var recorder = new SceneRecorder(new FakeTimeProvider(T0), bufferMinutes: 0);
        recorder.Start("Scène mémoire", "Lieu", includeRecentBuffer: false);
        var sceneId = recorder.ActiveSceneId!.Value;
        recorder.Capture(SceneChannel.Say, null, Aria, "en file", new DateTimeOffset(2026, 12, 21, 20, 0, 1, TimeSpan.Zero));

        // Le disque a une version PLUS ANCIENNE des métadonnées et des entrées.
        repo.Scenes[sceneId] = new Scene { Id = sceneId, Title = "Version disque" };
        repo.Entries[sceneId] = [E(1, "déjà écrit")];

        var reader = new SceneSnapshotReader(repo, queue, recorder);
        var result = await reader.ReadAsync(sceneId, offset: 0);

        // Métadonnées = copie MÉMOIRE (pas la version disque périmée).
        result.Scene.Should().NotBeNull();
        result.Scene!.Title.Should().Be("Scène mémoire");
        // Entrées en file retournées (lues avant le disque).
        result.Pending.Select(e => e.Text).Should().Equal("en file");
        // Page disque lue.
        result.Page.Entries.Select(e => e.Text).Should().Equal("déjà écrit");
        // Pas de flush pour une scène active.
        queue.Events.Should().NotContain("Flush");
    }

    [Fact]
    public async Task SceneTerminee_FlushPuisDisque_DansOrdre()
    {
        var trace = new List<string>();
        var repo = new RecordingSceneRepository { Trace = trace };
        var queue = new FakeSceneWriteQueue { Trace = trace };
        var recorder = new SceneRecorder(new FakeTimeProvider(T0), bufferMinutes: 0);
        var sceneId = Guid.NewGuid();
        repo.Scenes[sceneId] = new Scene { Id = sceneId, Title = "Version disque" };
        repo.Entries[sceneId] = [E(1)];

        var reader = new SceneSnapshotReader(repo, queue, recorder);
        var result = await reader.ReadAsync(sceneId, offset: 0);

        result.Scene.Should().NotBeNull();
        result.Scene!.Title.Should().Be("Version disque");
        result.Pending.Should().BeEmpty();
        // Flush AVANT la lecture disque des métadonnées.
        trace.Should().Contain("Flush");
        trace.IndexOf("Flush").Should().BeLessThan(trace.IndexOf($"LoadScene:{sceneId}"));
    }

    [Fact]
    public async Task SceneSupprimee_SceneNull()
    {
        var repo = new RecordingSceneRepository();
        var queue = new FakeSceneWriteQueue();
        var recorder = new SceneRecorder(new FakeTimeProvider(T0), bufferMinutes: 0);

        var reader = new SceneSnapshotReader(repo, queue, recorder);
        var result = await reader.ReadAsync(Guid.NewGuid(), offset: 0);

        result.Scene.Should().BeNull();
        result.Page.Entries.Should().BeEmpty();
        result.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task Offset_TransmisAuRepository()
    {
        var repo = new RecordingSceneRepository();
        var queue = new FakeSceneWriteQueue();
        var recorder = new SceneRecorder(new FakeTimeProvider(T0), bufferMinutes: 0);
        var sceneId = Guid.NewGuid();
        repo.Scenes[sceneId] = new Scene { Id = sceneId, Title = "T" };
        repo.Entries[sceneId] = [E(1), E(2), E(3)];

        var reader = new SceneSnapshotReader(repo, queue, recorder);
        var result = await reader.ReadAsync(sceneId, offset: 2);

        // Le fake interprète l'offset comme un index : seule l'entrée 3 reste.
        result.Page.Entries.Select(e => e.Id).Should().Equal(3);
    }
}
