using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.UseCases;

public sealed class UpdateSceneSelectionUseCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static (SceneRecorder Recorder, FakeTimeProvider Clock) MakeRecorder()
    {
        var clock = new FakeTimeProvider(T0);
        return (new SceneRecorder(clock), clock);
    }

    [Fact]
    public async Task Execute_WithoutActiveScene_Throws()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);

        var act = () => useCase.ExecuteAsync(ParticipantMode.Selected, [Alice]);

        await act.Should().ThrowAsync<InvalidOperationException>();
        writeQueue.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_AfterStop_FinishedSceneIsNotModifiable()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Stop();

        var act = () => useCase.ExecuteAsync(ParticipantMode.Selected, [Alice]);

        await act.Should().ThrowAsync<InvalidOperationException>();
        writeQueue.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_UpdatesSceneThenEnqueues_WithoutFlush()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);

        await useCase.ExecuteAsync(ParticipantMode.Selected, [Alice, Bob]);

        // UpdateCurrentScene puis EnqueueScene : la sélection survit à un crash
        // dès le cycle d'écriture du writer. Pas de flush demandé ici.
        writeQueue.Events.Should().Equal("Enqueue");
        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Selected);
        recorder.CurrentScene.SelectedParticipants.Should().Equal(Alice, Bob);
        writeQueue.EnqueuedScenes.Should().ContainSingle()
            .Which.SelectedParticipants.Should().Equal(Alice, Bob);
    }

    [Fact]
    public async Task Execute_CopiesTheParticipantsList()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        var participants = new List<Speaker> { Alice };

        await useCase.ExecuteAsync(ParticipantMode.Selected, participants);
        participants.Add(Bob);

        recorder.CurrentScene!.SelectedParticipants.Should().ContainSingle().Which.Should().Be(Alice);
    }

    [Fact]
    public async Task Execute_WhilePaused_IsAllowed()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Pause();

        await useCase.ExecuteAsync(ParticipantMode.Selected, [Alice]);

        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Selected);
        writeQueue.Events.Should().Equal("Enqueue");
    }

    [Fact]
    public async Task Execute_SwitchBackToEveryone_ClearsSelection()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false,
            ParticipantMode.Selected, [Alice]);

        await useCase.ExecuteAsync(ParticipantMode.Everyone, []);

        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Everyone);
        recorder.CurrentScene.SelectedParticipants.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- Préremplissage Everyone → Selected

    [Fact]
    public async Task Execute_EveryoneToSelected_EmptyList_PrefillsFromSpeakers_WithoutLocal()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        var local = new Speaker("Lia", "MondeL");
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false); // Everyone
        recorder.Capture(SceneChannel.Say, null, Alice, "a", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, local, "moi", isLocal: true);

        await useCase.ExecuteAsync(ParticipantMode.Selected, [], local);

        // Prérempli avec les personnes ayant déjà parlé, SANS le joueur local,
        // dans la même opération sous le verrou (ordre de première apparition).
        recorder.CurrentScene!.ParticipantMode.Should().Be(ParticipantMode.Selected);
        recorder.CurrentScene.SelectedParticipants.Select(s => s.Key)
            .Should().Equal("Alice@MondeA", "Bob@MondeB");

        // Aucun message d'une personne ayant déjà parlé n'est perdu.
        recorder.Capture(SceneChannel.Say, null, Bob, "toujours là", isLocal: false);
        recorder.PeekPending().Should().Contain(p => p.Entry.Text == "toujours là");
    }

    [Fact]
    public async Task Execute_EveryoneToSelected_NonEmptyList_KeepsIt()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        var local = new Speaker("Lia", "MondeL");
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false);
        recorder.Capture(SceneChannel.Say, null, Alice, "a", isLocal: false);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);

        await useCase.ExecuteAsync(ParticipantMode.Selected, [Alice], local);

        // Si la liste n'est pas vide, elle est gardée telle quelle (pas de préremplissage).
        recorder.CurrentScene!.SelectedParticipants.Should().ContainSingle().Which.Should().Be(Alice);
    }

    [Fact]
    public async Task Execute_AlreadySelected_EmptyList_KeepsEmpty_NoPrefill()
    {
        var (recorder, _) = MakeRecorder();
        var writeQueue = new FakeSceneWriteQueue();
        var useCase = new UpdateSceneSelectionUseCase(recorder, writeQueue);
        var local = new Speaker("Lia", "MondeL");
        recorder.Start("Scène", "Ul'dah", includeRecentBuffer: false,
            ParticipantMode.Selected, [Alice]);
        recorder.Capture(SceneChannel.Say, null, Bob, "b", isLocal: false);

        // Déjà en Selected : vider la liste ne déclenche PAS de préremplissage
        // (le retrait volontaire de tous est respecté).
        await useCase.ExecuteAsync(ParticipantMode.Selected, [], local);

        recorder.CurrentScene!.SelectedParticipants.Should().BeEmpty();
    }
}
