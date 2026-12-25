using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Players;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests de ParticipantsViewModel : contextes, candidats et lectures jeu.</summary>
public sealed class ParticipantsViewModelTests
{
    private static readonly Speaker Local = new("Personnage Test", "Monde Test");
    private static readonly Speaker Alice = new("Alice Durand", "Cerberus");
    private static readonly Speaker Bob = new("Bob Martin", "Lich");

    private readonly FakeRecordingStatus _status = new();
    private readonly FakeUpdateSceneSelectionUseCase _updateSelection = new();
    private readonly FakeMainThread _mainThread = new();
    private readonly FakeSceneLogLogger _logger = new();
    private readonly FakeGameContext _game = new();
    private readonly UiOperations _ui;

    public ParticipantsViewModelTests()
    {
        _ui = new UiOperations(_mainThread, _logger);
        _game.LocalPlayer = Local;
    }

    private ParticipantsViewModel CreateVm()
        => new(_status, _updateSelection, _ui, _game);

    private void Activate(Scene scene)
    {
        _status.CurrentScene = scene;
        _status.ActiveSceneId = scene.Id;
        _status.State = RecorderState.Recording;
    }

    private static Scene ActiveScene(params Speaker[] participants)
        => new()
        {
            Id = Guid.NewGuid(),
            Status = SceneStatus.Recording,
            ParticipantMode = ParticipantMode.Everyone,
            SelectedParticipants = participants.ToList(),
        };

    [Fact]
    public void AvantScene_AjouterRetirerEtDoublon_SansUseCase()
    {
        var vm = CreateVm();
        vm.Update();
        vm.IsDuringScene.Should().BeFalse();

        vm.Add(Alice);
        vm.Add(new Speaker(Alice.Name, null));
        vm.Participants.Should().ContainSingle().Which.Should().Be(Alice);

        vm.SetMode(ParticipantMode.Selected);
        vm.Mode.Should().Be(ParticipantMode.Selected);
        _updateSelection.Requests.Should().BeEmpty();

        vm.Remove(new Speaker(Alice.Name, null));
        vm.Participants.Should().BeEmpty();
        _updateSelection.Requests.Should().BeEmpty();
    }

    [Fact]
    public void PendantScene_Ajout_UseCaseAvecModeListeEtJoueurLocal()
    {
        var scene = ActiveScene(Alice);
        Activate(scene);
        var vm = CreateVm();
        vm.Update();
        vm.IsDuringScene.Should().BeTrue();

        vm.Add(Bob);

        var request = _updateSelection.Requests.Should().ContainSingle().Which;
        request.Mode.Should().Be(ParticipantMode.Selected);
        request.Participants.Should().HaveCount(2);
        request.Participants.Should().Contain(Alice);
        request.Participants.Should().Contain(Bob);
        request.LocalPlayer.Should().Be(Local);
    }

    [Fact]
    public void PendantScene_Retrait_UseCaseAvecModeListeEtJoueurLocal()
    {
        var scene = ActiveScene(Alice, Bob);
        scene.ParticipantMode = ParticipantMode.Selected;
        Activate(scene);
        var vm = CreateVm();
        vm.Update();

        vm.Remove(Alice);

        var request = _updateSelection.Requests.Should().ContainSingle().Which;
        request.Mode.Should().Be(ParticipantMode.Selected);
        request.Participants.Should().ContainSingle().Which.Should().Be(Bob);
        request.LocalPlayer.Should().Be(Local);
    }

    [Fact]
    public void PendantScene_ChangementMode_UseCaseAvecModeListeEtJoueurLocal()
    {
        var scene = ActiveScene(Alice);
        scene.ParticipantMode = ParticipantMode.Selected;
        Activate(scene);
        var vm = CreateVm();
        vm.Update();

        vm.SetMode(ParticipantMode.Everyone);

        var request = _updateSelection.Requests.Should().ContainSingle().Which;
        request.Mode.Should().Be(ParticipantMode.Everyone);
        request.Participants.Should().ContainSingle().Which.Should().Be(Alice);
        request.LocalPlayer.Should().Be(Local);
    }

    [Fact]
    public void TroisSources_RechercheSansAccents_EtPersonnesChoisiesAbsentes()
    {
        var chosen = new Speaker("Choisi", "Monde");
        var elodie = new Speaker("Élodie", "Monde");
        _status.RecentBufferSpeakers = [elodie, Alice, chosen];
        _game.NearbyPlayers =
        [
            new PlayerCandidate("Élodie", "Monde", 12f),
            new PlayerCandidate("Alice", "Monde", 5f),
        ];
        _game.PartyMembers =
        [
            new PlayerCandidate("Élodie Team", "Monde", null),
            new PlayerCandidate("Alice", "Monde", null),
        ];

        var vm = CreateVm();
        vm.Update();
        vm.Add(chosen);
        vm.Query = "elodie";

        vm.Candidates.Should().ContainSingle().Which.Speaker.Should().Be(elodie);

        vm.SelectSource(CandidateSource.Nearby);
        var nearby = vm.Candidates.Should().ContainSingle().Which;
        nearby.Speaker.Name.Should().Be("Élodie");
        nearby.Distance.Should().Be(12f);

        vm.SelectSource(CandidateSource.Party);
        vm.Candidates.Should().ContainSingle().Which.Speaker.Name.Should().Be("Élodie Team");
        vm.Candidates.Select(c => c.Speaker).Should().NotContain(chosen);
    }

    [Fact]
    public void AutourEtEquipe_AucuneLectureSansClic()
    {
        var vm = CreateVm();

        vm.Update();
        _ = vm.Candidates;
        vm.RefreshCandidates();
        _game.NearbyReadCount.Should().Be(0);
        _game.PartyReadCount.Should().Be(0);

        vm.SelectSource(CandidateSource.Nearby);
        _game.NearbyReadCount.Should().Be(1);
        _game.PartyReadCount.Should().Be(0);

        vm.SelectSource(CandidateSource.Party);
        _game.NearbyReadCount.Should().Be(1);
        _game.PartyReadCount.Should().Be(1);
    }

    [Fact]
    public void Update_NeLitCurrentSceneQuUneFois()
    {
        Activate(ActiveScene(Alice));
        _status.OutOfSelectionSpeakers = [Bob];
        var vm = CreateVm();

        vm.Update();

        _status.CurrentSceneReadCount.Should().Be(1);
        _status.ActiveSceneIdReadCount.Should().Be(1);
        _game.LocalPlayerReadCount.Should().Be(1);

        _ = vm.Mode;
        _ = vm.Participants;
        _ = vm.EnrolledRows;
        _ = vm.Candidates;
        _ = vm.IsDuringScene;

        _status.CurrentSceneReadCount.Should().Be(1);
        _status.ActiveSceneIdReadCount.Should().Be(1);
        _game.LocalPlayerReadCount.Should().Be(1);
    }
}
