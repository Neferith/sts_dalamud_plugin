using System.Diagnostics;
using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Repository;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Services;

public sealed class SceneWriterTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    private static (SceneRecorder Recorder, FakeTimeProvider Clock) MakeRecorder()
    {
        var clock = new FakeTimeProvider(T0);
        return (new SceneRecorder(clock), clock);
    }

    /// <summary>Writer dont la boucle périodique est neutralisée (intervalle d'1 h) : les tests pilotent via FlushAsync.</summary>
    private static SceneWriter MakeWriter(
        SceneLog.Domain.Repositories.ISceneRepository repo,
        SceneRecorder recorder,
        FakeSceneLogLogger? logger = null)
        => new(repo, recorder, logger ?? new FakeSceneLogLogger(), flushInterval: TimeSpan.FromHours(1));

    [Fact]
    public async Task Flush_WritesEntriesPerScene_AndAcknowledges()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        recorder.Capture(SceneChannel.Say, null, Alice, "A2");
        var sceneA = recorder.CurrentScene!;
        recorder.Stop();
        writer.EnqueueScene(sceneA);

        recorder.Start("B", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "B1");
        var sceneB = recorder.CurrentScene!;
        writer.EnqueueScene(sceneB);

        await writer.FlushAsync();

        recorder.PendingCount.Should().Be(0);
        var entriesA = await repo.LoadEntriesAsync(sceneA.Id);
        entriesA.Entries.Select(e => e.Text).Should().Equal("A1", "A2");
        var entriesB = await repo.LoadEntriesAsync(sceneB.Id);
        entriesB.Entries.Select(e => e.Text).Should().Equal("B1");
        writer.LastError.Should().BeNull();
    }

    [Fact]
    public async Task Flush_GroupsConsecutiveEntriesBySceneId()
    {
        var repo = new RecordingSceneRepository();
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        var sceneA = recorder.CurrentScene!;
        var entryA1 = recorder.PeekPending()[0].Entry;
        recorder.Stop();

        recorder.Start("B", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "B1");
        recorder.Capture(SceneChannel.Say, null, Alice, "B2");
        var sceneBId = recorder.CurrentScene!.Id;
        recorder.Stop();

        // Reprise de A : une nouvelle entrée A2 s'ajoute après les B dans la file.
        recorder.ResumeInterrupted(sceneA, [entryA1]);
        recorder.Capture(SceneChannel.Say, null, Alice, "A2");

        await writer.FlushAsync();

        repo.Calls.Where(c => c.StartsWith("Append:")).Should().Equal(
            $"Append:{sceneA.Id}:1",
            $"Append:{sceneBId}:1,2",
            $"Append:{sceneA.Id}:2");
        recorder.PendingCount.Should().Be(0);
        repo.Entries[sceneA.Id].Select(e => e.Text).Should().Equal("A1", "A2");
    }

    [Fact]
    public async Task Flush_AfterCapture_EnqueuesFreshMetadataWithoutExplicitEnqueue()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        recorder.Capture(SceneChannel.Say, null, new Speaker("Bob", null), "A2");
        var sceneId = recorder.CurrentScene!.Id;

        await writer.FlushAsync(); // sans aucun EnqueueScene explicite

        var metadata = await repo.LoadSceneAsync(sceneId);
        metadata.Should().NotBeNull();
        metadata!.EntryCount.Should().Be(2);
        metadata.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob");
    }

    [Fact]
    public async Task Flush_WritesEntriesBeforeMetadata()
    {
        var repo = new RecordingSceneRepository();
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        writer.EnqueueScene(recorder.CurrentScene!);

        await writer.FlushAsync();

        var firstSave = repo.Calls.FindIndex(c => c.StartsWith("Save:"));
        var lastAppend = repo.Calls.FindLastIndex(c => c.StartsWith("Append:"));
        firstSave.Should().BeGreaterThan(lastAppend);
    }

    [Fact]
    public async Task Flush_EntryWriteFailure_KeepsPending_ThenRetriesWithoutDuplicates()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        recorder.Capture(SceneChannel.Say, null, Alice, "A2");
        var sceneA = recorder.CurrentScene!;

        // Verrou réel : entries.jsonl existe et est ouvert sans partage.
        Directory.CreateDirectory(temp.SceneDir(sceneA.Id));
        var entriesPath = Path.Combine(temp.SceneDir(sceneA.Id), "entries.jsonl");
        await File.WriteAllTextAsync(entriesPath, string.Empty);
        var lockStream = new FileStream(entriesPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await writer.FlushAsync();

        writer.LastError.Should().NotBeNull();
        recorder.PendingCount.Should().Be(2); // rien n'est perdu

        lockStream.Dispose(); // déverrouillage : nouvel essai au cycle suivant
        await writer.FlushAsync();

        recorder.PendingCount.Should().Be(0);
        writer.LastError.Should().BeNull();
        var entries = await repo.LoadEntriesAsync(sceneA.Id);
        entries.Entries.Select(e => e.Text).Should().Equal("A1", "A2"); // ni perte ni doublon
    }

    [Fact]
    public async Task Flush_Outage_LogsOncePerOutage_HidesIdAndClearsAfterSuccess()
    {
        const string playerMessage = "Impossible d'écrire la scène sur le disque. Nouvel essai automatique.";
        var firstFailure = new IOException("détail disque");
        var repo = new RecordingSceneRepository { AppendFailure = firstFailure };
        var logger = new FakeSceneLogLogger();
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder, logger);
        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "texte confidentiel");
        var sceneId = recorder.CurrentScene!.Id;

        await writer.FlushAsync();
        await writer.FlushAsync();
        await writer.FlushAsync();

        writer.LastError.Should().Be(playerMessage);
        writer.LastError.Should().NotContain(sceneId.ToString());
        recorder.PendingCount.Should().Be(1, "les messages restent en file pour les retries");
        var firstLog = logger.Errors.Should().ContainSingle().Which;
        firstLog.Message.Should().Contain(sceneId.ToString());
        firstLog.Message.Should().NotContain("texte confidentiel");
        firstLog.Exception.Should().BeSameAs(firstFailure);

        repo.AppendFailure = null;
        await writer.FlushAsync();

        writer.LastError.Should().BeNull();
        recorder.PendingCount.Should().Be(0);

        repo.AppendFailure = new IOException("nouvelle panne");
        recorder.Capture(SceneChannel.Say, null, Alice, "autre texte");
        await writer.FlushAsync();

        logger.Errors.Should().HaveCount(2);
        logger.Errors[1].Message.Should().Contain(sceneId.ToString());
        writer.LastError.Should().Be(playerMessage);
    }

    [Fact]
    public async Task Flush_MetadataFailure_KeepsScenePending_PreservesFinishedAndEndedAt()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, clock) = MakeRecorder();
        var logger = new FakeSceneLogLogger();
        using var writer = MakeWriter(repo, recorder, logger);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        writer.EnqueueScene(recorder.CurrentScene!);
        await writer.FlushAsync(); // scene.json de A existe (Recording)

        clock.Advance(TimeSpan.FromMinutes(30));
        recorder.Stop(); // A devient Finished avec EndedAt
        writer.EnqueueScene(recorder.CurrentScene!);
        var sceneAId = recorder.CurrentScene!.Id;
        var endedAt = recorder.CurrentScene!.EndedAt;

        // Verrou réel sur scene.json de A : sa mise à jour Finished échoue.
        var scenePath = Path.Combine(temp.SceneDir(sceneAId), "scene.json");
        var lockStream = new FileStream(scenePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        // Pendant ce temps, on démarre B : A ne doit pas être perdu.
        recorder.Start("B", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "B1");
        writer.EnqueueScene(recorder.CurrentScene!);

        await writer.FlushAsync();

        writer.LastError.Should().Be("Impossible d'écrire la scène sur le disque. Nouvel essai automatique.");
        writer.LastError.Should().NotContain(sceneAId.ToString());
        logger.Errors.Should().ContainSingle().Which.Message.Should().Contain(sceneAId.ToString());

        lockStream.Dispose();
        await writer.FlushAsync(); // nouvel essai

        writer.LastError.Should().BeNull();
        var reloadedA = await repo.LoadSceneAsync(sceneAId);
        reloadedA!.Status.Should().Be(SceneStatus.Finished);
        reloadedA.EndedAt.Should().Be(endedAt);
    }

    [Fact]
    public async Task JournalWins_WhenEntriesOutnumberEntryCount()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();

        // Simule un crash entre l'écriture des entrées et celle de scene.json :
        // le journal contient 3 lignes, les métadonnées n'en déclarent qu'1.
        var scene = new Scene { Id = Guid.NewGuid(), Title = "Crash", Status = SceneStatus.Recording, StartedAt = T0, EntryCount = 1 };
        await repo.SaveSceneAsync(scene);
        await repo.AppendEntriesAsync(scene.Id,
        [
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un"),
            new SceneEntry(2, T0, SceneChannel.Say, null, Alice, "deux"),
            new SceneEntry(3, T0, SceneChannel.Say, null, Alice, "trois"),
        ]);

        // Au chargement, le journal fait foi.
        var entries = await repo.LoadEntriesAsync(scene.Id);
        var metadata = await repo.LoadSceneAsync(scene.Id);
        recorder.ResumeInterrupted(metadata!, entries.Entries);

        recorder.CurrentScene!.EntryCount.Should().Be(3);
        recorder.PeekPending().Should().BeEmpty();
        recorder.Capture(SceneChannel.Say, null, Alice, "quatre");
        recorder.PeekPending().Should().ContainSingle().Which.Entry.Id.Should().Be(4);
    }

    [Fact]
    public async Task Flush_ConcurrentCalls_NeverWriteInParallel()
    {
        var repo = new RecordingSceneRepository { AppendDelay = TimeSpan.FromMilliseconds(50) };
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        recorder.Capture(SceneChannel.Say, null, Alice, "A2");

        await Task.WhenAll(writer.FlushAsync(), writer.FlushAsync(), writer.FlushAsync());

        repo.MaxConcurrency.Should().Be(1);
    }

    [Fact]
    public async Task Loop_WritesPeriodicallyWithoutManualFlush()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();
        using var writer = new SceneWriter(repo, recorder, new FakeSceneLogLogger(), flushInterval: TimeSpan.FromMilliseconds(50));

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        var sceneAId = recorder.CurrentScene!.Id;

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (recorder.PendingCount > 0 && DateTime.UtcNow < deadline)
            await Task.Delay(20);

        recorder.PendingCount.Should().Be(0);
        var entries = await repo.LoadEntriesAsync(sceneAId);
        entries.Entries.Should().ContainSingle().Which.Text.Should().Be("A1");
    }

    [Fact]
    public async Task Dispose_FlushesRemainingEntries()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();
        var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");
        var sceneAId = recorder.CurrentScene!.Id;

        writer.Dispose();

        var entries = await repo.LoadEntriesAsync(sceneAId);
        entries.Entries.Should().ContainSingle().Which.Text.Should().Be("A1");
    }

    [Fact]
    public void Dispose_WithSlowWrite_ReturnsWithinTimeout()
    {
        var repo = new RecordingSceneRepository { AppendDelay = TimeSpan.FromSeconds(10) };
        var (recorder, _) = MakeRecorder();
        var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "Lieu", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "A1");

        var stopwatch = Stopwatch.StartNew();
        writer.Dispose();
        stopwatch.Stop();

        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5)); // 3 s max + marge
    }

    // ---------------------------------------------------------------- Suppression (lot 5.1)

    [Fact]
    public async Task Delete_ActiveScene_RefusedInsideWriter()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("Active", "L", includeRecentBuffer: false);
        var activeId = recorder.CurrentScene!.Id;

        // Appel direct du writer, sans use case : les vérifications sont DANS le writer.
        var act = () => writer.DeleteSceneAsync(activeId);
        var refusal = (await act.Should().ThrowAsync<SceneLog.Domain.UseCases.SceneRefusedException>()).Which;
        refusal.Message.Should().NotContain(activeId.ToString());
    }

    [Fact]
    public async Task Delete_SceneWithPendingEntries_RefusedInsideWriter()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder();
        using var writer = MakeWriter(repo, recorder);

        recorder.Start("A", "L", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "pas encore écrit");
        var id = recorder.CurrentScene!.Id;
        recorder.Stop(); // entrées toujours en attente (aucun flush)

        var act = () => writer.DeleteSceneAsync(id);
        var refusal = (await act.Should().ThrowAsync<SceneLog.Domain.UseCases.SceneRefusedException>()).Which;
        refusal.Message.Should().NotContain(id.ToString());
    }

    [Fact]
    public async Task Delete_Success_RemovesSceneDirectory()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder(); // idle
        using var writer = MakeWriter(repo, recorder);

        var id = Guid.NewGuid();
        await repo.SaveSceneAsync(new Scene { Id = id, Title = "S", StartedAt = T0, Status = SceneStatus.Finished });
        await repo.AppendEntriesAsync(id, [new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un")]);
        Directory.Exists(temp.SceneDir(id)).Should().BeTrue();

        await writer.DeleteSceneAsync(id);

        Directory.Exists(temp.SceneDir(id)).Should().BeFalse();
    }

    [Fact]
    public async Task Delete_DropsPendingMetadata_AndKeepsOtherScenes()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var (recorder, _) = MakeRecorder(); // idle, rien en attente
        using var writer = MakeWriter(repo, recorder);

        var idA = Guid.NewGuid();
        var idB = Guid.NewGuid();
        var sceneA = new Scene { Id = idA, Title = "A", StartedAt = T0, Status = SceneStatus.Finished };
        var sceneB = new Scene { Id = idB, Title = "B", StartedAt = T0, Status = SceneStatus.Finished };
        await repo.SaveSceneAsync(sceneA);
        await repo.SaveSceneAsync(sceneB);

        // Métadonnées en attente pour A et B.
        writer.EnqueueScene(sceneA);
        writer.EnqueueScene(sceneB);

        await writer.DeleteSceneAsync(idB);
        await writer.FlushAsync();

        // A : métadonnées écrites. B : dossier supprimé et métadonnées en attente retirées → pas recréé.
        File.Exists(Path.Combine(temp.SceneDir(idA), "scene.json")).Should().BeTrue();
        Directory.Exists(temp.SceneDir(idB)).Should().BeFalse();
    }
}
