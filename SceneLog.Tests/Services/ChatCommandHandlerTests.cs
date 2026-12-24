using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Services;

/// <summary>
/// Tests de ChatCommandHandler : analyse de /scenelog start, pause, resume, stop,
/// config et sans argument — majuscules, espaces en trop, titre avec espaces,
/// commande inconnue — et événements SceneStarted/SceneStopped levés seulement
/// après un succès (via le vrai UiOperations et un faux fil du jeu).
/// </summary>
public sealed class ChatCommandHandlerTests
{
    // ---------------------------------------------------------------- Fakes de use cases

    private sealed class FakeStartScene : IStartSceneUseCase
    {
        public string? Title;
        public string? Place;
        public bool IncludeRecentBuffer;
        public CleaningOptions? Cleaning;
        public ParticipantMode Mode;
        public IReadOnlyList<Speaker>? Selected;
        public string? GamePlace;
        public Exception? Failure;

        public Task ExecuteAsync(string title, string place, bool includeRecentBuffer,
            CleaningOptions defaultCleaning, ParticipantMode participantMode = ParticipantMode.Everyone,
            IReadOnlyList<Speaker>? selectedParticipants = null, string? gamePlace = null)
        {
            Title = title;
            Place = place;
            IncludeRecentBuffer = includeRecentBuffer;
            Cleaning = defaultCleaning;
            Mode = participantMode;
            Selected = selectedParticipants;
            GamePlace = gamePlace;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }

    private sealed class FakeSimpleUseCase : IPauseSceneUseCase, IResumeSceneUseCase, IStopSceneUseCase
    {
        public int Calls;
        public Exception? Failure;

        public Task ExecuteAsync()
        {
            Calls++;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }

    // ---------------------------------------------------------------- Montage

    private readonly FakeMainThread _mainThread = new();
    private readonly FakeSceneLogLogger _logger = new();
    private readonly FakeGameContext _gameContext = new();
    private readonly FakeWindowNavigator _navigator = new();
    private readonly FakeStartScene _start = new();
    private readonly FakeSimpleUseCase _pause = new();
    private readonly FakeSimpleUseCase _resume = new();
    private readonly FakeSimpleUseCase _stop = new();
    private readonly SceneSettings _settings = new();
    private readonly ChatCommandHandler _handler;
    private int _startedCount;
    private int _stoppedCount;

    public ChatCommandHandlerTests()
    {
        var uiOperations = new UiOperations(_mainThread, _logger);
        _handler = new ChatCommandHandler(
            _start, _pause, _resume, _stop,
            uiOperations, _gameContext, _navigator, _settings);
        _handler.SceneStarted += () => _startedCount++;
        _handler.SceneStopped += () => _stoppedCount++;
    }

    // ---------------------------------------------------------------- Commandes

    [Fact]
    public async Task Start_TitreAvecEspaces_LieuxDuContexte_EtEvenementApresSucces()
    {
        _handler.HandleCommand("/scenelog", "start Ma belle scène");

        // L'action démarre de façon synchrone : le use case a déjà été appelé.
        _start.Title.Should().Be("Ma belle scène");
        _start.Place.Should().Be("Taverne du Quai");       // lieu courant du contexte
        _start.GamePlace.Should().Be("Lieu en cache");      // lieu en cache du contexte
        _start.IncludeRecentBuffer.Should().BeFalse("la commande reste sans rattrapage");
        _start.Mode.Should().Be(ParticipantMode.Everyone, "la commande start reste en « Tout le monde »");
        _start.Cleaning.Should().BeSameAs(_settings.Cleaning);
        _startedCount.Should().Be(0, "l'événement ne passe que par le fil du jeu, après succès");

        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        _startedCount.Should().Be(1);
        _stoppedCount.Should().Be(0);
    }

    [Fact]
    public async Task Start_MajusculesEtEspacesEnTrop()
    {
        _handler.HandleCommand("/scenelog", "  START   Titre  ");

        _start.Title.Should().Be("Titre");
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();
        _startedCount.Should().Be(1);
    }

    [Fact]
    public async Task Pause_Resume_Stop_AppellentLeursUseCases()
    {
        _handler.HandleCommand("/scenelog", "pause");
        _handler.HandleCommand("/scenelog", "resume");
        _handler.HandleCommand("/scenelog", "stop");

        _pause.Calls.Should().Be(1);
        _resume.Calls.Should().Be(1);
        _stop.Calls.Should().Be(1);

        // TROIS opérations lancées : attendre les trois continuations avant de
        // pomper, sinon les événements pourraient arriver après les assertions.
        await _mainThread.WaitForPostsAsync(3);
        _mainThread.Pump();

        _startedCount.Should().Be(0);
        _stoppedCount.Should().Be(1, "seul stop lève SceneStopped");
    }

    [Fact]
    public void Config_OuvreLesReglages()
    {
        _handler.HandleCommand("/scenelog", "config");

        _navigator.SettingsCount.Should().Be(1);
        _start.Title.Should().BeNull("aucun use case appelé");
    }

    [Fact]
    public void SansArgument_BasculeLaFenetrePrincipale()
    {
        _handler.HandleCommand("/scenelog", "");
        _handler.HandleCommand("/scenelog", "   ");

        _navigator.ToggleCount.Should().Be(2);
    }

    [Fact]
    public void CommandeInconnue_BasculeLaFenetrePrincipale()
    {
        _handler.HandleCommand("/scenelog", "foo bar");

        _navigator.ToggleCount.Should().Be(1);
        _start.Title.Should().BeNull();
    }

    [Fact]
    public async Task Evenements_LevésSeulementApresUnSucces()
    {
        _start.Failure = new InvalidOperationException("refusé");
        _stop.Failure = new InvalidOperationException("refusé");

        _handler.HandleCommand("/scenelog", "start");
        _handler.HandleCommand("/scenelog", "stop");

        // DEUX opérations en échec : attendre les deux continuations, sinon le
        // test pourrait réussir sans avoir rien vérifié.
        await _mainThread.WaitForPostsAsync(2);
        _mainThread.Pump();

        _startedCount.Should().Be(0, "échec du démarrage : pas de SceneStarted");
        _stoppedCount.Should().Be(0, "échec de l'arrêt : pas de SceneStopped");
    }
}
