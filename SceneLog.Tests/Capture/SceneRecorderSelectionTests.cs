using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Capture;

/// <summary>
/// Tests du choix des participants (lot 5.3) : filtre en mode Selected, joueur local
/// toujours enregistré (flag IsLocal posé par le mapper, jamais recomparé ici),
/// tampon filtré à la promotion, liste « ont parlé hors sélection ».
/// </summary>
public sealed class SceneRecorderSelectionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);

    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");
    private static readonly Speaker Local = new("Lia", "MondeL");

    private static (SceneRecorder Recorder, FakeTimeProvider Clock) MakeRecorder(int bufferMinutes = 10, int maxBufferEntries = 2000)
    {
        var clock = new FakeTimeProvider(T0);
        return (new SceneRecorder(clock, bufferMinutes, maxBufferEntries), clock);
    }

    private static void StartSelected(SceneRecorder recorder, params Speaker[] participants)
        => recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false,
            ParticipantMode.Selected, participants);

    // ---------------------------------------------------------------- Filtre en enregistrement

    [Fact]
    public void Capture_SelectedMode_OutOfSelection_IsNotRecorded()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice);

        recorder.Capture(SceneChannel.Say, null, Bob, "hors sélection", isLocal: false);

        recorder.PendingCount.Should().Be(0);
        recorder.CurrentScene!.EntryCount.Should().Be(0);
        recorder.CurrentScene.Speakers.Should().BeEmpty();
    }

    [Fact]
    public void Capture_SelectedMode_FilteredMessages_DoNotConsumeIds()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice);

        recorder.Capture(SceneChannel.Say, null, Bob, "jeté", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "un", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "jeté aussi", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "deux", isLocal: false);

        var pending = recorder.PeekPending();
        pending.Select(p => p.Entry.Id).Should().Equal(1, 2);
        pending.Select(p => p.Entry.Text).Should().Equal("un", "deux");
    }

    [Fact]
    public void Capture_SelectedMode_NullSpeaker_IsNotRecorded()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice);

        recorder.Capture(SceneChannel.Random, null, null, "jet sans locuteur", isLocal: false);

        recorder.PendingCount.Should().Be(0);
    }

    [Fact]
    public void Capture_SelectedMode_LocalPlayer_IsAlwaysRecorded()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice); // le joueur local n'est PAS dans la sélection

        recorder.Capture(SceneChannel.Say, null, Local, "message du joueur local", isLocal: true);

        recorder.PeekPending().Should().ContainSingle()
            .Which.Entry.Text.Should().Be("message du joueur local");
        recorder.CurrentScene!.EntryCount.Should().Be(1);
    }

    [Fact]
    public void Capture_SelectedMode_MatchesByNameOnly_WhenOneWorldUnknown()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice); // Alice@MondeA

        // Même nom, monde inconnu : correspondance par nom seul.
        recorder.Capture(SceneChannel.Say, null, new Speaker("Alice", null), "monde inconnu", isLocal: false);
        // Même nom, autre monde : pas de correspondance.
        recorder.Capture(SceneChannel.Say, null, new Speaker("Alice", "MondeZ"), "autre monde", isLocal: false);

        recorder.PeekPending().Should().ContainSingle()
            .Which.Entry.Text.Should().Be("monde inconnu");
    }

    [Fact]
    public void Capture_EveryoneMode_RecordsEverything()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        recorder.Capture(SceneChannel.Say, null, Bob, "un", isLocal: false);
        recorder.Capture(SceneChannel.Random, null, null, "deux", isLocal: false);

        recorder.PendingCount.Should().Be(2);
    }

    // ---------------------------------------------------------------- Modification en cours de scène

    [Fact]
    public void UpdateCurrentScene_AddParticipant_RecordsNewMessagesOnly()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);

        recorder.Capture(SceneChannel.Say, null, Alice, "avant l'ajout", isLocal: false);
        recorder.PendingCount.Should().Be(0);

        recorder.UpdateCurrentScene(s => s.SelectedParticipants.Add(Alice));
        recorder.Capture(SceneChannel.Say, null, Alice, "après l'ajout", isLocal: false);

        // Le passé n'est pas récupéré : seule la nouvelle entrée est en file.
        recorder.PeekPending().Should().ContainSingle()
            .Which.Entry.Text.Should().Be("après l'ajout");
    }

    [Fact]
    public void UpdateCurrentScene_RemoveParticipant_KeepsAlreadyWrittenLines()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice, Bob);

        recorder.Capture(SceneChannel.Say, null, Bob, "avant le retrait", isLocal: false);

        recorder.UpdateCurrentScene(s => s.SelectedParticipants.RemoveAll(p => p.Matches(Bob)));
        recorder.Capture(SceneChannel.Say, null, Bob, "après le retrait", isLocal: false);

        // La ligne déjà écrite est conservée, la nouvelle est filtrée.
        recorder.PeekPending().Should().ContainSingle()
            .Which.Entry.Text.Should().Be("avant le retrait");
    }

    [Fact]
    public void CurrentScene_CopyHasIndependentSelectedParticipants()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice);

        var copy = recorder.CurrentScene!;
        copy.SelectedParticipants.Add(Bob);
        copy.ParticipantMode = ParticipantMode.Everyone;

        recorder.CurrentScene!.SelectedParticipants.Should().ContainSingle().Which.Should().Be(Alice);
        recorder.CurrentScene.ParticipantMode.Should().Be(ParticipantMode.Selected);
    }

    [Fact]
    public void Start_SelectedMode_CopiesTheParticipantsList()
    {
        var (recorder, _) = MakeRecorder();
        var participants = new List<Speaker> { Alice };

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false,
            ParticipantMode.Selected, participants);
        participants.Add(Bob);

        recorder.CurrentScene!.SelectedParticipants.Should().ContainSingle().Which.Should().Be(Alice);
    }

    // ---------------------------------------------------------------- Tampon filtré à la promotion

    [Fact]
    public void Start_SelectedMode_FiltersBufferAtPromotion()
    {
        var (recorder, clock) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "d'Alice", T0, isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "de Bob", T0.AddMinutes(1), isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Local, "du local", T0.AddMinutes(2), isLocal: true);
        clock.Advance(TimeSpan.FromMinutes(3));

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true,
            ParticipantMode.Selected, [Alice]);

        var pending = recorder.PeekPending();
        pending.Select(p => p.Entry.Text).Should().Equal("d'Alice", "du local");
        pending.Select(p => p.Entry.Id).Should().Equal(1, 2); // Ids continus
        recorder.CurrentScene!.EntryCount.Should().Be(2);
        // StartedAt = première entrée RETENUE.
        recorder.CurrentScene.StartedAt.Should().Be(T0);
        recorder.BufferedCount.Should().Be(0);
    }

    [Fact]
    public void Start_SelectedMode_NoRetainedEntry_StartedAtIsStartTime()
    {
        var (recorder, clock) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Bob, "de Bob", T0, isLocal: false);
        clock.Advance(TimeSpan.FromMinutes(5));
        var startTime = clock.GetUtcNow();

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true,
            ParticipantMode.Selected, [Alice]);

        recorder.PendingCount.Should().Be(0);
        recorder.CurrentScene!.EntryCount.Should().Be(0);
        recorder.CurrentScene.StartedAt.Should().Be(startTime);
    }

    [Fact]
    public void Start_EveryoneMode_PromotesWholeBuffer()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "un", T0, isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "deux", T0.AddMinutes(1), isLocal: false);

        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: true);

        recorder.PeekPending().Select(p => p.Entry.Text).Should().Equal("un", "deux");
        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Everyone);
        recorder.CurrentScene.SelectedParticipants.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- Ont parlé hors sélection

    [Fact]
    public void OutOfSelection_EachPersonOnce_MostRecentFirst()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder, Alice);

        recorder.Capture(SceneChannel.Say, null, Bob, "b1", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, new Speaker("Chloé", "MondeC"), "c1", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "b2", isLocal: false);

        recorder.OutOfSelectionSpeakers.Select(s => s.Key).Should().Equal("Bob@MondeB", "Chloé@MondeC");
    }

    [Fact]
    public void OutOfSelection_CappedAtFifty_KeepsMostRecent()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);

        for (var i = 1; i <= 55; i++)
            recorder.Capture(SceneChannel.Say, null, new Speaker($"P{i}", $"Monde{i}"), $"m{i}", isLocal: false);

        var list = recorder.OutOfSelectionSpeakers;
        list.Should().HaveCount(50);
        list[0].Name.Should().Be("P55"); // plus récente en premier
        list[49].Name.Should().Be("P6"); // les 5 plus anciennes sont sorties
    }

    [Fact]
    public void OutOfSelection_ClearedOnStop()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);
        recorder.OutOfSelectionSpeakers.Should().NotBeEmpty();

        recorder.Stop();

        recorder.OutOfSelectionSpeakers.Should().BeEmpty();
    }

    [Fact]
    public void OutOfSelection_ClearedOnStart()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);
        recorder.Stop();

        StartSelected(recorder, Alice);

        recorder.OutOfSelectionSpeakers.Should().BeEmpty();
    }

    [Fact]
    public void OutOfSelection_RemovedWhenAddedToSelection()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);
        recorder.OutOfSelectionSpeakers.Should().ContainSingle();

        recorder.UpdateCurrentScene(s => s.SelectedParticipants.Add(Bob));

        recorder.OutOfSelectionSpeakers.Should().BeEmpty();
    }

    [Fact]
    public void OutOfSelection_EmptyInEveryoneMode()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);
        recorder.OutOfSelectionSpeakers.Should().NotBeEmpty();

        recorder.UpdateCurrentScene(s => s.ParticipantMode = ParticipantMode.Everyone);

        recorder.OutOfSelectionSpeakers.Should().BeEmpty();
    }

    [Fact]
    public void OutOfSelection_LocalPlayerAndNullSpeaker_NotTracked()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);

        recorder.Capture(SceneChannel.Say, null, Local, "local", isLocal: true);
        recorder.Capture(SceneChannel.Random, null, null, "sans locuteur", isLocal: false);

        recorder.OutOfSelectionSpeakers.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- Reprise après crash

    [Fact]
    public void ResumeInterrupted_KeepsParticipantSelection_AndFilters()
    {
        var (recorder, _) = MakeRecorder();
        var interrupted = new Scene
        {
            Id = Guid.NewGuid(),
            Title = "Scène interruptue",
            Status = SceneStatus.Recording,
            StartedAt = T0,
            ParticipantMode = ParticipantMode.Selected,
            SelectedParticipants = [Alice],
        };
        var existing = new[]
        {
            new SceneEntry(1, T0, SceneChannel.Say, null, Alice, "déjà écrit"),
        };

        recorder.ResumeInterrupted(interrupted, existing);

        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Selected);
        recorder.CurrentScene.SelectedParticipants.Should().ContainSingle().Which.Should().Be(Alice);

        recorder.Capture(SceneChannel.Say, null, Bob, "hors sélection", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "dans la sélection", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Local, "local", isLocal: true);

        recorder.PeekPending().Select(p => p.Entry.Text).Should().Equal("dans la sélection", "local");
    }

    [Fact]
    public void ResumeInterrupted_ClearsOutOfSelectionList()
    {
        var (recorder, _) = MakeRecorder();
        StartSelected(recorder);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);
        recorder.OutOfSelectionSpeakers.Should().NotBeEmpty();

        // Stop vide déjà la liste (à l'arrêt) : la reprise part d'une liste vide,
        // et le nettoyage défensif de ResumeInterrupted garantit la post-condition.
        recorder.Stop();
        recorder.ResumeInterrupted(new Scene
        {
            Id = Guid.NewGuid(),
            Title = "Reprise",
            Status = SceneStatus.Recording,
            StartedAt = T0,
            ParticipantMode = ParticipantMode.Selected,
            SelectedParticipants = [Alice],
        }, []);

        recorder.OutOfSelectionSpeakers.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- Ont parlé récemment (tampon, avant démarrage)

    [Fact]
    public void RecentBufferSpeakers_Distinct_MostRecentFirst()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Alice, "a1", T0, isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "b1", T0.AddMinutes(1), isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "a2", T0.AddMinutes(2), isLocal: false);

        // Une personne une seule fois, à sa position la plus récente.
        recorder.RecentBufferSpeakers.Select(s => s.Key).Should().Equal("Alice@MondeA", "Bob@MondeB");
    }

    [Fact]
    public void RecentBufferSpeakers_ExcludesLocalPlayer()
    {
        var (recorder, _) = MakeRecorder();
        recorder.Capture(SceneChannel.Say, null, Local, "moi", T0, isLocal: true);
        recorder.Capture(SceneChannel.Say, null, Alice, "a", T0.AddMinutes(1), isLocal: false);

        recorder.RecentBufferSpeakers.Select(s => s.Key).Should().Equal("Alice@MondeA");
    }

    [Fact]
    public void RecentBufferSpeakers_ExcludesNullSpeaker_AndEmptyBuffer()
    {
        var (recorder, _) = MakeRecorder();
        recorder.RecentBufferSpeakers.Should().BeEmpty();

        recorder.Capture(SceneChannel.Random, null, null, "jet sans locuteur", T0, isLocal: false);

        recorder.RecentBufferSpeakers.Should().BeEmpty();
    }
}
