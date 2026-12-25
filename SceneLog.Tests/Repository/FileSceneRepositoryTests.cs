using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Repository;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Repository;

public sealed class FileSceneRepositoryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    private static Scene MakeScene(Guid id, string title = "Scène", DateTimeOffset? startedAt = null) => new()
    {
        Id = id,
        Title = title,
        Place = "Ul'dah",
        StartedAt = startedAt ?? T0,
        EndedAt = T0.AddHours(1),
        Status = SceneStatus.Finished,
        EntryCount = 2,
        Speakers = [Alice, new Speaker("Bob", null)],
        ExcludedSpeakers = ["Bob"],
        ExcludedChannels = [SceneChannel.Party],
        Aliases = { ["Alice@MondeA"] = "Ali" },
        Overrides = { [1] = EntryOverride.Hide },
        Cleaning = new CleaningOptions { KeepRolls = false, CleanSimpleParentheses = true },
    };

    private static SceneEntry MakeEntry(int id, string text = "Bonjour") =>
        new(id, T0.AddMinutes(id), SceneChannel.Say, null, Alice, text);

    // ---------------------------------------------------------------- Métadonnées

    [Fact]
    public async Task SaveAndLoadScene_RoundTrip()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());

        await repo.SaveSceneAsync(scene);
        var loaded = await repo.LoadSceneAsync(scene.Id);

        loaded.Should().NotBeNull();
        loaded!.Id.Should().Be(scene.Id);
        loaded.Title.Should().Be("Scène");
        loaded.Place.Should().Be("Ul'dah");
        loaded.StartedAt.Should().Be(scene.StartedAt);
        loaded.EndedAt.Should().Be(scene.EndedAt);
        loaded.Status.Should().Be(SceneStatus.Finished);
        loaded.EntryCount.Should().Be(2);
        loaded.Speakers.Should().BeEquivalentTo(scene.Speakers);
        loaded.ExcludedSpeakers.Should().BeEquivalentTo("Bob");
        loaded.ExcludedChannels.Should().BeEquivalentTo(new[] { SceneChannel.Party });
        loaded.Aliases.Should().Equal(scene.Aliases);
        loaded.Overrides.Should().Equal(scene.Overrides);
        loaded.Cleaning.KeepRolls.Should().BeFalse();
        loaded.Cleaning.CleanSimpleParentheses.Should().BeTrue();
        File.Exists(System.IO.Path.Combine(temp.SceneDir(scene.Id), "scene.json")).Should().BeTrue();
    }

    [Fact]
    public async Task LoadScene_OldFileWithoutExcludedChannels_ReadsEmptyList()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));

        // scene.json écrit avant l'ajout d'ExcludedChannels : le champ est absent.
        var json = """
        {
          "SchemaVersion": 1,
          "Id": "ID_PLACEHOLDER",
          "Title": "Ancienne scène",
          "Place": "",
          "StartedAt": "2026-12-21T20:00:00+00:00",
          "EndedAt": "2026-12-21T21:00:00+00:00",
          "Status": "Finished",
          "EntryCount": 0,
          "Speakers": [],
          "ExcludedSpeakers": [],
          "Aliases": {},
          "Overrides": {},
          "Cleaning": { "KeepRolls": true, "CleanSimpleParentheses": false }
        }
        """.Replace("ID_PLACEHOLDER", id.ToString());
        await File.WriteAllTextAsync(System.IO.Path.Combine(temp.SceneDir(id), "scene.json"), json);

        var loaded = await repo.LoadSceneAsync(id);

        loaded.Should().NotBeNull();
        loaded!.Title.Should().Be("Ancienne scène");
        loaded.ExcludedChannels.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveAndLoadScene_ParticipantSelection_RoundTrip()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());
        scene.ParticipantMode = ParticipantMode.Selected;
        scene.SelectedParticipants = [Alice, new Speaker("Bob", null)];

        await repo.SaveSceneAsync(scene);
        var loaded = await repo.LoadSceneAsync(scene.Id);

        loaded.Should().NotBeNull();
        loaded!.ParticipantMode.Should().Be(ParticipantMode.Selected);
        loaded.SelectedParticipants.Should().BeEquivalentTo(scene.SelectedParticipants);
    }

    [Fact]
    public async Task LoadScene_OldFileWithoutParticipantFields_ReadsEveryone()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));

        // scene.json écrit avant l'ajout de ParticipantMode/SelectedParticipants : absents.
        var json = """
        {
          "SchemaVersion": 1,
          "Id": "ID_PLACEHOLDER",
          "Title": "Ancienne scène",
          "Place": "",
          "StartedAt": "2026-12-21T20:00:00+00:00",
          "EndedAt": "2026-12-21T21:00:00+00:00",
          "Status": "Finished",
          "EntryCount": 0,
          "Speakers": [],
          "ExcludedSpeakers": [],
          "ExcludedChannels": [],
          "Aliases": {},
          "Overrides": {},
          "Cleaning": { "KeepRolls": true, "CleanSimpleParentheses": false }
        }
        """.Replace("ID_PLACEHOLDER", id.ToString());
        await File.WriteAllTextAsync(System.IO.Path.Combine(temp.SceneDir(id), "scene.json"), json);

        var loaded = await repo.LoadSceneAsync(id);

        loaded.Should().NotBeNull();
        loaded!.ParticipantMode.Should().Be(ParticipantMode.Everyone);
        loaded.SelectedParticipants.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveAndLoadScene_StartGamePlace_RoundTrip()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());
        scene.StartGamePlace = "Ul'dah - Hall des marché";

        await repo.SaveSceneAsync(scene);
        var loaded = await repo.LoadSceneAsync(scene.Id);

        loaded.Should().NotBeNull();
        loaded!.StartGamePlace.Should().Be("Ul'dah - Hall des marché");
    }

    [Fact]
    public async Task LoadScene_OldFileWithoutStartGamePlace_ReadsNull()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));

        // scene.json écrit avant l'ajout de StartGamePlace : le champ est absent.
        var json = """
        {
          "SchemaVersion": 1,
          "Id": "ID_PLACEHOLDER",
          "Title": "Ancienne scène",
          "Place": "",
          "StartedAt": "2026-12-21T20:00:00+00:00",
          "EndedAt": "2026-12-21T21:00:00+00:00",
          "Status": "Finished",
          "EntryCount": 0,
          "Speakers": [],
          "ExcludedSpeakers": [],
          "ExcludedChannels": [],
          "Aliases": {},
          "Overrides": {},
          "Cleaning": { "KeepRolls": true, "CleanSimpleParentheses": false }
        }
        """.Replace("ID_PLACEHOLDER", id.ToString());
        await File.WriteAllTextAsync(System.IO.Path.Combine(temp.SceneDir(id), "scene.json"), json);

        var loaded = await repo.LoadSceneAsync(id);

        loaded.Should().NotBeNull();
        loaded!.StartGamePlace.Should().BeNull();
    }

    [Fact]
    public async Task LoadScene_WithoutSceneJson_ReconstructionEntryCountExcludesPlaceChange()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));

        // Journal sans scene.json : message, PlaceChange, message.
        await repo.AppendEntriesAsync(id,
        [
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un"),
            new SceneEntry(2, T0.AddMinutes(5), SceneChannel.PlaceChange, null, null, "B"),
            new SceneEntry(3, T0.AddMinutes(5), SceneChannel.Say, null, Alice, "deux"),
        ]);

        var loaded = await repo.LoadSceneAsync(id);

        loaded.Should().NotBeNull();
        loaded!.EntryCount.Should().Be(2); // messages seulement
        loaded.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA");
        loaded.StartedAt.Should().Be(T0);
        // Rien n'est écrit à la lecture.
        File.Exists(System.IO.Path.Combine(temp.SceneDir(id), "scene.json")).Should().BeFalse();
    }

    [Fact]
    public async Task LoadScene_MissingScene_ReturnsNull()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);

        var loaded = await repo.LoadSceneAsync(Guid.NewGuid());

        loaded.Should().BeNull();
    }

    [Fact]
    public async Task LoadScene_CorruptedFile_ThrowsClearExceptionNotNull()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));
        await File.WriteAllTextAsync(System.IO.Path.Combine(temp.SceneDir(id), "scene.json"), "{ ce n'est pas du json");

        var act = () => repo.LoadSceneAsync(id);

        var exception = (await act.Should().ThrowAsync<InvalidDataException>()).Which;
        exception.Message.Should().NotContain(id.ToString());
        exception.Should().BeOfType<InvalidDataException>();
        SceneException.GetSceneId(exception).Should().Be(id);
    }

    [Fact]
    public async Task ListScenes_ReturnsScenesNewestFirst()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var old = MakeScene(Guid.NewGuid(), "Vieille", T0);
        var recent = MakeScene(Guid.NewGuid(), "Récente", T0.AddDays(1));
        await repo.SaveSceneAsync(old);
        await repo.SaveSceneAsync(recent);

        var library = await repo.ListScenesAsync();

        library.Scenes.Select(s => s.Title).Should().Equal("Récente", "Vieille");
        library.Unreadable.Should().BeEmpty();
    }

    [Fact]
    public async Task ListScenes_CorruptedSceneAmongValids_ReportsUnreadableWithoutBlocking()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var valid = MakeScene(Guid.NewGuid());
        await repo.SaveSceneAsync(valid);
        var corruptId = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(corruptId));
        await File.WriteAllTextAsync(System.IO.Path.Combine(temp.SceneDir(corruptId), "scene.json"), "corrompu");

        var library = await repo.ListScenesAsync();

        library.Scenes.Should().ContainSingle().Which.Id.Should().Be(valid.Id);
        library.Unreadable.Should().ContainSingle().Which.SceneId.Should().Be(corruptId);
        library.Unreadable.Should().ContainSingle().Which.Error.Should().NotContain(corruptId.ToString());
    }

    [Fact]
    public async Task ListScenes_DossierIllisible_TroisChargementsUneSeuleErreurComplete()
    {
        using var temp = new TempDirectory();
        var logger = new FakeSceneLogLogger();
        var repo = new FileSceneRepository(temp.Path, logger: logger);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));
        await File.WriteAllTextAsync(Path.Combine(temp.SceneDir(id), "scene.json"), "corrompu");

        for (var load = 0; load < 3; load++)
        {
            var library = await repo.ListScenesAsync();
            library.Unreadable.Should().ContainSingle().Which.SceneId.Should().Be(id);
        }

        logger.Warnings.Should().BeEmpty();
        var error = logger.Errors.Should().ContainSingle().Which;
        error.Message.Should().Contain(id.ToString());
        error.Exception.Should().BeOfType<InvalidDataException>()
            .Which.InnerException.Should().BeOfType<System.Text.Json.JsonException>();
    }

    [Fact]
    public async Task ListScenes_DossierRedevenuLisiblePuisIllisible_EstJournaliseANouveau()
    {
        using var temp = new TempDirectory();
        var logger = new FakeSceneLogLogger();
        var repo = new FileSceneRepository(temp.Path, logger: logger);
        var id = Guid.NewGuid();
        var scenePath = Path.Combine(temp.SceneDir(id), "scene.json");
        Directory.CreateDirectory(temp.SceneDir(id));
        await File.WriteAllTextAsync(scenePath, "corrompu");
        await repo.ListScenesAsync();
        logger.Errors.Should().ContainSingle();

        await repo.SaveSceneAsync(MakeScene(id));
        var readable = await repo.ListScenesAsync();
        readable.Scenes.Should().ContainSingle().Which.Id.Should().Be(id);
        readable.Unreadable.Should().BeEmpty();
        logger.Errors.Should().ContainSingle();

        await File.WriteAllTextAsync(scenePath, "de nouveau corrompu");
        var unreadable = await repo.ListScenesAsync();

        unreadable.Unreadable.Should().ContainSingle().Which.SceneId.Should().Be(id);
        logger.Errors.Should().HaveCount(2);
        logger.Errors.Should().OnlyContain(e => e.Message.Contains(id.ToString()));
    }

    [Fact]
    public async Task ListScenes_IgnoresFoldersWhoseNameIsNotAGuid()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var notAGuid = System.IO.Path.Combine(temp.ScenesRoot, "pas-un-guid");
        Directory.CreateDirectory(notAGuid);
        await File.WriteAllTextAsync(System.IO.Path.Combine(notAGuid, "scene.json"), "{}");

        var library = await repo.ListScenesAsync();

        library.Scenes.Should().BeEmpty();
        library.Unreadable.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveScene_SpeakerKey_IsNotWrittenInJson()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());

        await repo.SaveSceneAsync(scene);

        var raw = await File.ReadAllTextAsync(System.IO.Path.Combine(temp.SceneDir(scene.Id), "scene.json"));
        raw.Should().NotContain("\"Key\"");
        raw.Should().Contain("Alice");

        var loaded = await repo.LoadSceneAsync(scene.Id);
        loaded!.Speakers.Should().ContainSingle(s => s.Name == "Alice")
            .Which.Key.Should().Be("Alice@MondeA");
    }

    // ---------------------------------------------------------------- Entrées

    [Fact]
    public async Task AppendAndLoadEntries_RoundTrip()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        var entries = new[] { MakeEntry(1), MakeEntry(2, "L'été à l'aube"), MakeEntry(3) };

        await repo.AppendEntriesAsync(id, entries);
        var result = await repo.LoadEntriesAsync(id);

        result.Entries.Should().BeEquivalentTo(entries, options => options.WithStrictOrdering());
        result.IgnoredLines.Should().Be(0);

        var raw = await File.ReadAllTextAsync(System.IO.Path.Combine(temp.SceneDir(id), "entries.jsonl"));
        raw.Should().EndWith("\n");
        raw.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().HaveCount(3);
        raw.Should().Contain("\"Say\""); // énumérations en texte
    }

    [Fact]
    public async Task LoadEntries_TruncatedLastLine_IsIgnoredAndNotCounted()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1), MakeEntry(2)]);
        var path = System.IO.Path.Combine(temp.SceneDir(id), "entries.jsonl");
        await File.AppendAllTextAsync(path, "{\"Id\":3,\"At\":\"2026-12-21T20:03");

        var result = await repo.LoadEntriesAsync(id);

        result.Entries.Select(e => e.Id).Should().Equal(1, 2);
        result.IgnoredLines.Should().Be(0);
    }

    [Fact]
    public async Task LoadEntries_InvalidLineInMiddle_IsSkippedAndCounted()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = System.IO.Path.Combine(temp.SceneDir(id), "entries.jsonl");
        await File.AppendAllTextAsync(path, "ligne invalide\n");
        await repo.AppendEntriesAsync(id, [MakeEntry(3)]);

        var result = await repo.LoadEntriesAsync(id);

        result.Entries.Select(e => e.Id).Should().Equal(1, 3);
        result.IgnoredLines.Should().Be(1);
    }

    [Fact]
    public async Task AppendEntries_AfterTruncatedLastLine_RemovesItBeforeAdding()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1), MakeEntry(2)]);
        var path = System.IO.Path.Combine(temp.SceneDir(id), "entries.jsonl");
        await File.AppendAllTextAsync(path, "{\"Id\":3,\"At\":\"tronqué");

        await repo.AppendEntriesAsync(id, [MakeEntry(4)]);

        var result = await repo.LoadEntriesAsync(id);
        result.Entries.Select(e => e.Id).Should().Equal(1, 2, 4);
        result.IgnoredLines.Should().Be(0);
    }

    [Fact]
    public async Task AppendEntries_FailureMidWrite_RollsBackToPreviousSize()
    {
        using var temp = new TempDirectory();
        var id = Guid.NewGuid();
        // Flux qui échoue après 10 octets écrits : simule un disque qui lâche en cours d'ajout.
        var repo = new FileSceneRepository(temp.Path, (path, mode, access, share) =>
            new FailingStream(new FileStream(path, mode, access, share), bytesBeforeFailure: 10));
        var healthyRepo = new FileSceneRepository(temp.Path);
        await healthyRepo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = System.IO.Path.Combine(temp.SceneDir(id), "entries.jsonl");
        var sizeBefore = new FileInfo(path).Length;
        var contentBefore = await File.ReadAllTextAsync(path);

        var act = () => repo.AppendEntriesAsync(id, [MakeEntry(2), MakeEntry(3)]);

        await act.Should().ThrowAsync<IOException>();
        new FileInfo(path).Length.Should().Be(sizeBefore);
        (await File.ReadAllTextAsync(path)).Should().Be(contentBefore);
    }

    // ---------------------------------------------------------------- Suppression

    [Fact]
    public async Task DeleteScene_RemovesOnlyTheSceneDirectory()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var sceneA = MakeScene(Guid.NewGuid(), "A");
        var sceneB = MakeScene(Guid.NewGuid(), "B");
        await repo.SaveSceneAsync(sceneA);
        await repo.SaveSceneAsync(sceneB);
        await repo.AppendEntriesAsync(sceneA.Id, [MakeEntry(1)]);
        var rootFile = System.IO.Path.Combine(temp.Path, "autre.txt");
        await File.WriteAllTextAsync(rootFile, "ne pas toucher");

        await repo.DeleteSceneAsync(sceneA.Id);

        Directory.Exists(temp.SceneDir(sceneA.Id)).Should().BeFalse();
        Directory.Exists(temp.SceneDir(sceneB.Id)).Should().BeTrue();
        File.Exists(rootFile).Should().BeTrue();
    }

    [Fact]
    public async Task DeleteScene_MissingScene_HasNoEffect()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);

        var act = () => repo.DeleteSceneAsync(Guid.NewGuid());

        await act.Should().NotThrowAsync();
    }

    // ---------------------------------------------------------------- Reconstruction depuis le journal

    [Fact]
    public async Task LoadScene_WithoutSceneJson_ReconstructsFromJournalWithoutWriting()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id,
        [
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "un"),
            new SceneEntry(2, T0.AddMinutes(1), SceneChannel.Say, null, new Speaker("Bob", null), "deux"),
        ]);

        var scene = await repo.LoadSceneAsync(id);

        scene.Should().NotBeNull();
        scene!.Id.Should().Be(id);
        scene.Title.Should().Be("Scène récupérée");
        scene.Status.Should().Be(SceneStatus.Recording);
        scene.StartedAt.Should().Be(T0);
        scene.EntryCount.Should().Be(2);
        scene.Speakers.Select(s => s.Key).Should().BeEquivalentTo("Alice@MondeA", "Bob");
        // Ne rien écrire à la lecture :
        File.Exists(Path.Combine(temp.SceneDir(id), "scene.json")).Should().BeFalse();
    }

    [Fact]
    public async Task ListScenes_WithoutSceneJson_ReconstructsFromJournal()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);

        var library = await repo.ListScenesAsync();

        library.Scenes.Should().ContainSingle().Which.Id.Should().Be(id);
        library.Scenes[0].Title.Should().Be("Scène récupérée");
        library.Unreadable.Should().BeEmpty();
    }

    [Fact]
    public async Task LoadScene_WithoutSceneJsonAndNoValidEntries_ThrowsClearException()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));
        await File.WriteAllTextAsync(Path.Combine(temp.SceneDir(id), "entries.jsonl"), "ligne invalide\n");

        var act = () => repo.LoadSceneAsync(id);

        var exception = (await act.Should().ThrowAsync<InvalidDataException>()).Which;
        exception.Message.Should().NotContain(id.ToString());
        exception.Should().BeOfType<InvalidDataException>();
        SceneException.GetSceneId(exception).Should().Be(id);
    }

    [Fact]
    public async Task ListScenes_WithoutSceneJsonAndNoValidEntries_ReportsUnreadable()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.SceneDir(id));
        await File.WriteAllTextAsync(Path.Combine(temp.SceneDir(id), "entries.jsonl"), "ligne invalide\n");

        var library = await repo.ListScenesAsync();

        library.Scenes.Should().BeEmpty();
        library.Unreadable.Should().ContainSingle().Which.SceneId.Should().Be(id);
        library.Unreadable.Should().ContainSingle().Which.Error.Should().NotContain(id.ToString());
    }

    // ---------------------------------------------------------------- Dernière ligne sans \n

    [Fact]
    public async Task LoadEntries_ValidLastLineWithoutNewline_IsKept()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");
        // Ajoute une entrée VALIDE sans \n final (crash après écriture complète de la ligne).
        var validLine = System.Text.Json.JsonSerializer.Serialize(MakeEntry(2));
        await File.AppendAllTextAsync(path, validLine);

        var result = await repo.LoadEntriesAsync(id);

        result.Entries.Select(e => e.Id).Should().Equal(1, 2);
        result.IgnoredLines.Should().Be(0);
    }

    [Fact]
    public async Task AppendEntries_ValidLastLineWithoutNewline_AddsMissingNewlineBeforeAdding()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");
        var validLine = System.Text.Json.JsonSerializer.Serialize(MakeEntry(2));
        await File.AppendAllTextAsync(path, validLine); // sans \n final

        await repo.AppendEntriesAsync(id, [MakeEntry(3)]);

        var result = await repo.LoadEntriesAsync(id);
        result.Entries.Select(e => e.Id).Should().Equal(1, 2, 3);
        result.IgnoredLines.Should().Be(0);
        (await File.ReadAllTextAsync(path)).Should().EndWith("\n");
    }

    // ---------------------------------------------------------------- Validité

    [Fact]
    public async Task LoadEntries_EntryWithInvalidIdOrEmptyText_IsCountedAsInvalid()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");
        await File.AppendAllTextAsync(path, "{\"Id\":0,\"At\":\"2026-12-21T20:00:00+00:00\",\"Channel\":\"Say\",\"ChannelIndex\":null,\"Speaker\":null,\"Text\":\"zero\"}\n");
        await File.AppendAllTextAsync(path, "{\"Id\":5,\"At\":\"2026-12-21T20:00:00+00:00\",\"Channel\":\"Say\",\"ChannelIndex\":null,\"Speaker\":null,\"Text\":\"\"}\n");

        var result = await repo.LoadEntriesAsync(id);

        result.Entries.Select(e => e.Id).Should().Equal(1);
        result.IgnoredLines.Should().Be(2);
    }

    [Fact]
    public async Task LoadEntries_DuplicateIds_KeepsFirstOnly()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1, "première")]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");
        var duplicate = System.Text.Json.JsonSerializer.Serialize(MakeEntry(1, "doublon"));
        await File.AppendAllTextAsync(path, duplicate + "\n");

        var result = await repo.LoadEntriesAsync(id);

        result.Entries.Should().ContainSingle().Which.Text.Should().Be("première");
    }

    [Fact]
    public async Task LoadScene_MismatchedId_ThrowsClearException()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var folderId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        await repo.SaveSceneAsync(MakeScene(otherId));
        // Déplace le scene.json dans le dossier d'un autre id.
        Directory.CreateDirectory(temp.SceneDir(folderId));
        File.Move(Path.Combine(temp.SceneDir(otherId), "scene.json"), Path.Combine(temp.SceneDir(folderId), "scene.json"));

        var act = () => repo.LoadSceneAsync(folderId);

        var exception = (await act.Should().ThrowAsync<InvalidDataException>()).Which;
        exception.Message.Should().NotContain(folderId.ToString()).And.NotContain(otherId.ToString());
        exception.Should().BeOfType<InvalidDataException>();
        SceneException.GetSceneId(exception).Should().Be(folderId);
    }

    [Fact]
    public async Task LoadScene_UnsupportedSchemaVersion_ThrowsClearException()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());
        scene.SchemaVersion = 2;
        await repo.SaveSceneAsync(scene);

        var act = () => repo.LoadSceneAsync(scene.Id);

        var exception = (await act.Should().ThrowAsync<InvalidDataException>()).Which;
        exception.Message.Should().NotContain(scene.Id.ToString());
        exception.Should().BeOfType<InvalidDataException>();
        SceneException.GetSceneId(exception).Should().Be(scene.Id);
    }

    [Fact]
    public async Task ListScenes_InvalidSceneJson_ReportsUnreadableNeverOverwritten()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());
        scene.SchemaVersion = 99;
        await repo.SaveSceneAsync(scene);
        var rawBefore = await File.ReadAllTextAsync(Path.Combine(temp.SceneDir(scene.Id), "scene.json"));

        var library = await repo.ListScenesAsync();

        library.Scenes.Should().BeEmpty();
        library.Unreadable.Should().ContainSingle().Which.SceneId.Should().Be(scene.Id);
        // Jamais écrasé :
        (await File.ReadAllTextAsync(Path.Combine(temp.SceneDir(scene.Id), "scene.json"))).Should().Be(rawBefore);
    }

    // ---------------------------------------------------------------- Partage de fichier

    [Fact]
    public async Task LoadEntries_DuringConcurrentWrite_Succeeds()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");

        // Écriture en cours (même partage que le repository) : la lecture doit passer.
        await using var writeStream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);

        var result = await repo.LoadEntriesAsync(id);

        result.Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task AppendEntries_DuringConcurrentRead_Succeeds()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");

        // Lecture en cours (même partage que le repository) : l'écriture doit passer.
        await using var readStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        var act = () => repo.AppendEntriesAsync(id, [MakeEntry(2)]);

        await act.Should().NotThrowAsync();
        var result = await repo.LoadEntriesAsync(id);
        result.Entries.Select(e => e.Id).Should().Equal(1, 2);
    }

    // ---------------------------------------------------------------- Lisibilité du JSON

    [Fact]
    public async Task SaveScene_and_AppendEntries_KeepAccentsReadable()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid(), "L'été à l'aube");
        await repo.SaveSceneAsync(scene);
        await repo.AppendEntriesAsync(scene.Id, [MakeEntry(1, "Noël à l'aube")]);

        var sceneJson = await File.ReadAllTextAsync(Path.Combine(temp.SceneDir(scene.Id), "scene.json"));
        var entriesJson = await File.ReadAllTextAsync(Path.Combine(temp.SceneDir(scene.Id), "entries.jsonl"));

        sceneJson.Should().Contain("L'été à l'aube");
        sceneJson.Should().NotContain("\\u00E9");
        entriesJson.Should().Contain("Noël à l'aube");
        entriesJson.Should().NotContain("\\u00EB");
    }

    // ---------------------------------------------------------------- Lecture incrémentale par pages (lot 6.1)

    [Fact]
    public async Task LoadEntriesPage_FromZero_ReturnsAll_ThenEmptyPageAtSameOffset()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1), MakeEntry(2)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");

        var page1 = await repo.LoadEntriesPageAsync(id, 0);

        page1.Entries.Select(e => e.Id).Should().Equal(1, 2);
        page1.IgnoredLines.Should().Be(0);
        page1.NextOffset.Should().Be(new FileInfo(path).Length);

        var page2 = await repo.LoadEntriesPageAsync(id, page1.NextOffset);
        page2.Entries.Should().BeEmpty();
        page2.IgnoredLines.Should().Be(0);
        page2.NextOffset.Should().Be(page1.NextOffset);
    }

    [Fact]
    public async Task LoadEntriesPage_AfterAppend_ReturnsOnlyNewEntries()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1), MakeEntry(2)]);

        var page1 = await repo.LoadEntriesPageAsync(id, 0);
        await repo.AppendEntriesAsync(id, [MakeEntry(3), MakeEntry(4)]);

        var page2 = await repo.LoadEntriesPageAsync(id, page1.NextOffset);

        // Ne relit pas tout le fichier : seulement les nouvelles entrées.
        page2.Entries.Select(e => e.Id).Should().Equal(3, 4);
    }

    [Fact]
    public async Task LoadEntriesPage_UnterminatedValidLastLine_IncludedButOffsetNotPastIt()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1), MakeEntry(2)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");

        // Dernière ligne valide SANS \n (crash entre l'écriture et le retour à la ligne).
        var content = await File.ReadAllTextAsync(path);
        await File.WriteAllTextAsync(path, content.TrimEnd('\n'));

        var page1 = await repo.LoadEntriesPageAsync(id, 0);

        page1.Entries.Select(e => e.Id).Should().Equal(1, 2); // incluse
        page1.NextOffset.Should().BeLessThan(new FileInfo(path).Length); // l'offset ne la dépasse pas

        // Après un ajout (qui rétablit le \n), la page suivante RELIT cette ligne :
        // la fusion déduplique par Id (SceneReading.MergeEntries).
        await repo.AppendEntriesAsync(id, [MakeEntry(3)]);
        var page2 = await repo.LoadEntriesPageAsync(id, page1.NextOffset);

        page2.Entries.Select(e => e.Id).Should().Equal(2, 3);
        var merged = SceneReading.MergeEntries(page1.Entries, page2.Entries);
        merged.Select(e => e.Id).Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task LoadEntriesPage_InvalidCompleteLine_CountedAsIgnored()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var id = Guid.NewGuid();
        await repo.AppendEntriesAsync(id, [MakeEntry(1)]);
        var path = Path.Combine(temp.SceneDir(id), "entries.jsonl");
        await File.AppendAllTextAsync(path, "{\"Id\":2\" invalide\n");

        var page = await repo.LoadEntriesPageAsync(id, 0);

        page.Entries.Select(e => e.Id).Should().Equal(1);
        page.IgnoredLines.Should().Be(1);
        page.NextOffset.Should().Be(new FileInfo(path).Length);
    }

    [Fact]
    public async Task LoadEntriesPage_MissingFile_ReturnsEmptyPage()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);

        var page = await repo.LoadEntriesPageAsync(Guid.NewGuid(), 0);

        page.Entries.Should().BeEmpty();
        page.IgnoredLines.Should().Be(0);
        page.NextOffset.Should().Be(0);
    }

    // ---------------------------------------------------------------- Partage de scene.json (retouches 6.1)

    [Fact]
    public async Task LoadSceneAsync_WhileWriterHoldsFileOpen_Succeeds()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());
        await repo.SaveSceneAsync(scene);
        var path = Path.Combine(temp.SceneDir(scene.Id), "scene.json");

        // Un writer (remplacement atomique) tient le fichier ouvert EN ÉCRITURE :
        // la lecture ne doit pas échouer (sinon le partage est trop strict).
        await using var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileSceneRepository.SceneJsonReadShare);

        var loaded = await repo.LoadSceneAsync(scene.Id);

        loaded.Should().NotBeNull();
        loaded!.Id.Should().Be(scene.Id);
    }

    [Fact]
    public async Task AtomicFileReplacement_WhileReaderHoldsSceneJsonOpen_Succeeds()
    {
        using var temp = new TempDirectory();
        var repo = new FileSceneRepository(temp.Path);
        var scene = MakeScene(Guid.NewGuid());
        await repo.SaveSceneAsync(scene);
        var path = Path.Combine(temp.SceneDir(scene.Id), "scene.json");

        // Un lecteur (la vue lecture) tient scene.json ouvert avec le mode de partage
        // du repository : le remplacement atomique ne doit PAS être bloqué.
        // Éprouve le vrai chemin de production (AtomicFile), pas une simulation.
        await using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileSceneRepository.SceneJsonReadShare);
        var content = await File.ReadAllTextAsync(path);
        var newContent = content.Replace("\"Scène\"", "\"Scène remplacée\"");

        await AtomicFile.WriteAllTextAsync(path, newContent); // ne doit pas lever d'exception

        var loaded = await repo.LoadSceneAsync(scene.Id);
        loaded!.Title.Should().Be("Scène remplacée");
    }
}
