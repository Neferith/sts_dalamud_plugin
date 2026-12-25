using FluentAssertions;
using SceneLog.Domain.UseCases;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Services;

/// <summary>
/// Tests d'UiOperations (ex-RunCommand du plugin) : démarrage synchrone sur le fil
/// du jeu, erreur effacée au départ, exceptions synchrones et asynchrones affichées,
/// onSuccess sur le fil du jeu et seulement après un succès, identifiant de scène
/// dans le log et pas à l'écran. Le faux IMainThread diffère les rappels comme
/// Framework.RunOnTick.
/// </summary>
public sealed class UiOperationsTests
{
    private readonly FakeMainThread _mainThread = new();
    private readonly FakeSceneLogLogger _logger = new();
    private readonly UiOperations _operations;
    private int _failedCount;

    public UiOperationsTests()
    {
        _operations = new UiOperations(_mainThread, _logger);
        _operations.Failed += () => _failedCount++;
    }

    [Fact]
    public async Task Succes_OnSuccessAppeleSurLeFilDuJeu()
    {
        var onSuccess = false;
        var completion = new TaskCompletionSource();

        _operations.Run(() => completion.Task, () => onSuccess = true);

        // L'action a démarré de façon synchrone : l'opération est en cours.
        _operations.InProgress.Should().BeTrue();
        onSuccess.Should().BeFalse("onSuccess ne passe que par le fil du jeu");

        completion.SetResult();
        await _mainThread.WaitForPostsAsync(1);
        onSuccess.Should().BeFalse("toujours pas exécuté avant le pump du fil du jeu");

        _mainThread.Pump();

        onSuccess.Should().BeTrue();
        _operations.InProgress.Should().BeFalse();
        _operations.LastError.Should().BeNull();
        _failedCount.Should().Be(0);
    }

    [Fact]
    public void ExceptionSynchrone_AfficheeAussitot()
    {
        var onSuccess = false;

        _operations.Run(() => throw new InvalidOperationException("boom synchrone"), () => onSuccess = true);

        _operations.LastError.Should().Be("boom synchrone");
        _operations.InProgress.Should().BeFalse("une exception synchrone ne compte pas comme opération en cours");
        _failedCount.Should().Be(1);
        onSuccess.Should().BeFalse();
        _logger.Warnings.Should().ContainSingle(w => w.Contains("boom synchrone"));
        _logger.Errors.Should().BeEmpty("un refus normal ne doit pas être journalisé comme une erreur");
    }

    [Fact]
    public async Task ExceptionAsynchrone_AfficheeSurLeFilDuJeu()
    {
        var onSuccess = false;

        _operations.Run(
            () => Task.FromException(new InvalidOperationException("boom asynchrone")),
            () => onSuccess = true);

        _operations.InProgress.Should().BeTrue();
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        _operations.LastError.Should().Be("boom asynchrone");
        _operations.InProgress.Should().BeFalse();
        _failedCount.Should().Be(1);
        onSuccess.Should().BeFalse("onSuccess n'est jamais appelé après un échec");
    }

    [Fact]
    public async Task InProgress_PendantPuisApres()
    {
        var completion = new TaskCompletionSource();
        _operations.Run(() => completion.Task);

        _operations.InProgress.Should().BeTrue("pendant l'opération");

        completion.SetResult();
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        _operations.InProgress.Should().BeFalse("après la fin de l'opération");
    }

    [Fact]
    public async Task ErreurEffaceeAuLancementSuivant()
    {
        _operations.Run(() => throw new InvalidOperationException("première erreur"));
        _operations.LastError.Should().Be("première erreur");

        var completion = new TaskCompletionSource();
        _operations.Run(() => completion.Task);

        // Effacée AU DÉPART du lancement suivant, pas à la fin.
        _operations.LastError.Should().BeNull();

        completion.SetResult();
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();
        _operations.LastError.Should().BeNull();
    }

    [Fact]
    public async Task SceneRefusedException_IdentifiantDansLeLogPasALecran()
    {
        var sceneId = Guid.NewGuid();

        _operations.Run(() => Task.FromException(new SceneRefusedException(sceneId, "Cette scène est en cours.")));

        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        // À l'écran : le message joueur, sans identifiant.
        _operations.LastError.Should().Be("Cette scène est en cours.");
        _operations.LastError.Should().NotContain(sceneId.ToString());

        // Dans le log : l'identifiant de la scène, en avertissement et non en erreur.
        _logger.Warnings.Should().ContainSingle(w => w.Contains(sceneId.ToString()));
        _logger.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task InvalidDataExceptionAvecCause_ExceptionCompleteDansLeLogPasALecran()
    {
        var sceneId = Guid.NewGuid();
        var cause = new IOException("détail technique");
        var exception = SceneLog.Domain.Models.SceneException.WithSceneId(
            new InvalidDataException("SceneLog : scene.json illisible.", cause),
            sceneId);
        exception.Should().BeOfType<InvalidDataException>();

        _operations.Run(() => Task.FromException(exception));
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        _operations.LastError.Should().Be("SceneLog : scene.json illisible.");
        _operations.LastError.Should().NotContain(sceneId.ToString()).And.NotContain("détail technique");
        _logger.Warnings.Should().BeEmpty();
        var error = _logger.Errors.Should().ContainSingle().Which;
        error.Exception.Should().BeSameAs(exception);
        error.Exception.InnerException.Should().BeSameAs(cause);
        error.Message.Should().Contain(sceneId.ToString());
    }
}
