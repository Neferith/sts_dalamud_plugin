using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>Reprise et finition de scènes interrompues factices, à succès immédiat.</summary>
public sealed class FakeInterruptedSceneUseCases : IResumeInterruptedSceneUseCase, IFinishInterruptedSceneUseCase
{
    /// <summary>Identifiants dont la reprise a été demandée.</summary>
    public List<Guid> ResumeRequests { get; } = [];

    /// <summary>Identifiants dont la finition a été demandée.</summary>
    public List<Guid> FinishRequests { get; } = [];

    /// <inheritdoc/>
    Task IResumeInterruptedSceneUseCase.ExecuteAsync(Guid sceneId)
    {
        ResumeRequests.Add(sceneId);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    Task IFinishInterruptedSceneUseCase.ExecuteAsync(Guid sceneId)
    {
        FinishRequests.Add(sceneId);
        return Task.CompletedTask;
    }
}
