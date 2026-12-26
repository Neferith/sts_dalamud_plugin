using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>Pause, reprise et arrêt factices, avec échecs configurables.</summary>
public sealed class FakeSceneStateUseCases :
    IPauseSceneUseCase,
    IResumeSceneUseCase,
    IStopSceneUseCase
{
    /// <summary>Nombre d'appels à Pause.</summary>
    public int PauseCalls { get; private set; }

    /// <summary>Nombre d'appels à Resume.</summary>
    public int ResumeCalls { get; private set; }

    /// <summary>Nombre d'appels à Stop.</summary>
    public int StopCalls { get; private set; }

    /// <summary>Échec facultatif de Pause.</summary>
    public Exception? PauseFailure { get; set; }

    /// <summary>Échec facultatif de Resume.</summary>
    public Exception? ResumeFailure { get; set; }

    /// <summary>Échec facultatif de Stop.</summary>
    public Exception? StopFailure { get; set; }

    /// <inheritdoc/>
    Task IPauseSceneUseCase.ExecuteAsync()
    {
        PauseCalls++;
        return PauseFailure is null ? Task.CompletedTask : Task.FromException(PauseFailure);
    }

    /// <inheritdoc/>
    Task IResumeSceneUseCase.ExecuteAsync()
    {
        ResumeCalls++;
        return ResumeFailure is null ? Task.CompletedTask : Task.FromException(ResumeFailure);
    }

    /// <inheritdoc/>
    Task IStopSceneUseCase.ExecuteAsync()
    {
        StopCalls++;
        return StopFailure is null ? Task.CompletedTask : Task.FromException(StopFailure);
    }
}
