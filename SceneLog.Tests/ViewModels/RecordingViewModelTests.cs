using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests de RecordingViewModel : lieu, démarrage, tampon et cycle de vie.</summary>
public sealed class RecordingViewModelTests : IDisposable
{
    private static readonly Speaker Alice = new("Alice Durand", "Cerberus");
    private static readonly Speaker Bob = new("Bob Martin", "Lich");

    private sealed class Fixture : IDisposable
    {
        public FakeRecordingStatus Status { get; } = new();
        public FakeStartSceneUseCase StartUseCase { get; } = new();
        public FakeInterruptedSceneUseCases InterruptedUseCases { get; } = new();
        public FakeUpdateSceneSelectionUseCase UpdateSelection { get; } = new();
        public FakeListScenesUseCase ListScenes { get; } = new();
        public FakeListInterruptedScenesUseCase ListInterrupted { get; } = new();
        public FakeMainThread MainThread { get; } = new();
        public FakeSceneLogLogger Logger { get; } = new();
        public FakeGameContext Game { get; } = new();
        public FakeWindowNavigator Navigator { get; } = new();
        public SceneSettings Settings { get; } = new();
        public FakeSettingsStore SettingsStore { get; }
        public UiOperations Ui { get; }
        public LibraryStore Library { get; }
        public ParticipantsViewModel Participants { get; }
        public RecordingViewModel Vm { get; }

        public Fixture()
        {
            SettingsStore = new FakeSettingsStore(Settings);
            Ui = new UiOperations(MainThread, Logger);
            Library = new LibraryStore(ListScenes, ListInterrupted, MainThread);
            Participants = new ParticipantsViewModel(Status, UpdateSelection, Ui, Game);
            Vm = new RecordingViewModel(
                StartUseCase,
                InterruptedUseCases,
                InterruptedUseCases,
                Status,
                Library,
                Participants,
                Ui,
                Game,
                SettingsStore,
                Navigator);
        }

        public async Task PumpOneAsync()
        {
            await MainThread.WaitForPostsAsync(1);
            MainThread.Pump();
        }

        public Speaker ConfigurePendingStart()
        {
            Vm.Title = "Titre";
            Vm.Place = "Lieu saisi";
            Participants.SetMode(ParticipantMode.Selected);
            Participants.Add(Alice);
            Status.BufferedCount = 2;
            Vm.Update();
            Vm.IncludeRecent = true;
            return Alice;
        }

        public static Scene ActiveScene(Guid id)
            => new()
            {
                Id = id,
                Title = "Scène active",
                Status = SceneStatus.Recording,
                ParticipantMode = ParticipantMode.Everyone,
            };

        public void Dispose() => Vm.Dispose();
    }

    private readonly Fixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void Lieu_PrerempliAuChangementDeZone_SaufSaisieJoueur()
    {
        _f.Vm.Place.Should().Be(_f.Game.CurrentPlace);
        _f.Game.PlaceChangedSubscriberCount.Should().Be(1);

        _f.Game.CurrentPlace = "Auberge";
        _f.Game.RaisePlaceChanged();
        _f.Vm.Place.Should().Be("Auberge");

        _f.Vm.Place = "Lieu saisi";
        _f.Game.CurrentPlace = "Autre lieu";
        _f.Game.RaisePlaceChanged();
        _f.Vm.Place.Should().Be("Lieu saisi");
    }

    [Fact]
    public async Task StartSucces_VideSaisieSelectionEtLeveSceneStarted()
    {
        _f.ConfigurePendingStart();
        var started = 0;
        _f.Vm.SceneStarted += () => started++;

        _f.Vm.Start();
        _f.StartUseCase.Calls.Should().Be(1);
        started.Should().Be(0);
        _f.Vm.Title.Should().Be("Titre", "le succès n'est pas encore arrivé");

        _f.StartUseCase.Complete(0);
        await _f.PumpOneAsync();

        _f.Vm.Title.Should().BeEmpty();
        _f.Vm.Place.Should().Be(_f.Game.CurrentPlace);
        _f.Participants.Mode.Should().Be(ParticipantMode.Everyone);
        _f.Participants.Participants.Should().BeEmpty();
        _f.Participants.Source.Should().Be(CandidateSource.Spoken);
        started.Should().Be(1);
    }

    [Fact]
    public async Task StartEchec_GardeSaisieEtSelection_SansEvenement()
    {
        var speaker = _f.ConfigurePendingStart();
        var started = 0;
        _f.Vm.SceneStarted += () => started++;

        _f.Vm.Start();
        _f.StartUseCase.Fail(0, new IOException("échec démarrage"));
        await _f.PumpOneAsync();

        _f.Vm.Title.Should().Be("Titre");
        _f.Vm.Place.Should().Be("Lieu saisi");
        _f.Vm.IncludeRecent.Should().BeTrue();
        _f.Participants.Mode.Should().Be(ParticipantMode.Selected);
        _f.Participants.Participants.Should().ContainSingle().Which.Should().Be(speaker);
        started.Should().Be(0);
        _f.Ui.LastError.Should().Be("échec démarrage");
    }

    [Fact]
    public async Task Rattrapage_TransmisPuisRemisAFauxQuandTamponVide()
    {
        _f.Status.BufferedCount = 2;
        _f.Vm.Update();
        _f.Vm.IncludeRecent = true;

        _f.Vm.Start();
        _f.StartUseCase.Requests[0].IncludeRecent.Should().BeTrue();
        _f.StartUseCase.Complete(0);
        await _f.PumpOneAsync();

        _f.Status.BufferedCount = 0;
        _f.Vm.Update();
        _f.Vm.IncludeRecent.Should().BeFalse();
    }

    [Fact]
    public async Task Start_ValeursTransmisesCellesDuClic_MemeSiSaisieChangeEnsuite()
    {
        _f.Vm.Title = "Titre du clic";
        _f.Vm.Place = "Lieu du clic";
        _f.Status.BufferedCount = 1;
        _f.Vm.Update();
        _f.Vm.IncludeRecent = true;
        _f.Participants.SetMode(ParticipantMode.Selected);
        _f.Participants.Add(Alice);

        _f.Vm.Start();
        var request = _f.StartUseCase.Requests[0];

        _f.Vm.Title = "Titre modifié";
        _f.Vm.Place = "Lieu modifié";
        _f.Vm.IncludeRecent = false;
        _f.Participants.Add(Bob);

        request.Title.Should().Be("Titre du clic");
        request.Place.Should().Be("Lieu du clic");
        request.IncludeRecent.Should().BeTrue();
        request.Mode.Should().Be(ParticipantMode.Selected);
        request.Participants.Should().ContainSingle().Which.Should().Be(Alice);
        request.GamePlace.Should().Be(_f.Game.CachedPlace);

        _f.StartUseCase.Complete(0);
        await _f.PumpOneAsync();
    }

    [Fact]
    public void ResumeInterrupted_ImpossiblePendantUneSceneActive()
    {
        var sceneId = Guid.NewGuid();
        _f.Status.CurrentScene = Fixture.ActiveScene(sceneId);
        _f.Status.ActiveSceneId = sceneId;
        _f.Status.State = RecorderState.Recording;
        _f.Vm.Update();

        _f.Vm.CanResumeInterrupted.Should().BeFalse();
        _f.Vm.ResumeInterrupted(sceneId);
        _f.InterruptedUseCases.ResumeRequests.Should().BeEmpty();

        _f.Status.ActiveSceneId = null;
        _f.Vm.Update();
        _f.Vm.CanResumeInterrupted.Should().BeTrue();
        _f.Vm.ResumeInterrupted(sceneId);
        _f.InterruptedUseCases.ResumeRequests.Should().ContainSingle().Which.Should().Be(sceneId);
    }

    [Fact]
    public void ApresDispose_ChangementDeZoneNeFaitPlusRien()
    {
        var initial = _f.Vm.Place;
        _f.Vm.Dispose();
        _f.Game.PlaceChangedSubscriberCount.Should().Be(0);

        _f.Game.CurrentPlace = "Nouveau lieu";
        _f.Game.RaisePlaceChanged();

        _f.Vm.Place.Should().Be(initial);
    }

    [Fact]
    public void Update_LitUneCopieEtExposeLeSnapshotDuBandeau()
    {
        var sceneId = Guid.NewGuid();
        var scene = Fixture.ActiveScene(sceneId);
        _f.Status.CurrentScene = scene;
        _f.Status.ActiveSceneId = sceneId;
        _f.Status.State = RecorderState.Paused;

        _f.Vm.Update();

        _f.Status.CurrentSceneReadCount.Should().Be(1);
        _f.Status.ActiveSceneIdReadCount.Should().Be(1);
        _f.Vm.CurrentScene.Should().BeSameAs(scene);
        _f.Vm.ActiveSceneId.Should().Be(sceneId);
        _f.Vm.State.Should().Be(RecorderState.Paused);
        _f.Vm.IsRecording.Should().BeTrue("une scène en pause reste une scène active");

        _ = _f.Vm.CurrentScene;
        _ = _f.Vm.IsRecording;
        _f.Status.CurrentSceneReadCount.Should().Be(1);
        _f.Status.ActiveSceneIdReadCount.Should().Be(1);
    }
}
