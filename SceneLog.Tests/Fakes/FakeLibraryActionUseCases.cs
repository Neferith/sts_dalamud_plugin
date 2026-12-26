using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>Valeurs capturées lors d'un renommage.</summary>
public sealed record RenameSceneRequest(Guid SceneId, string Title, string Place);

/// <summary>Renommage et suppression factices, avec issues configurables.</summary>
public sealed class FakeLibraryActionUseCases : IRenameSceneUseCase, IDeleteSceneUseCase
{
    /// <summary>Renommages reçus.</summary>
    public List<RenameSceneRequest> RenameRequests { get; } = [];

    /// <summary>Suppressions reçues.</summary>
    public List<Guid> DeleteRequests { get; } = [];

    /// <summary>Échec facultatif du renommage.</summary>
    public Exception? RenameFailure { get; set; }

    /// <summary>Échec facultatif de la suppression.</summary>
    public Exception? DeleteFailure { get; set; }

    /// <summary>Tâche contrôlée facultative pour le prochain renommage.</summary>
    public TaskCompletionSource<bool>? PendingRename { get; set; }

    /// <inheritdoc/>
    public Task ExecuteAsync(Guid sceneId, string title, string place)
    {
        RenameRequests.Add(new RenameSceneRequest(sceneId, title, place));
        if (PendingRename is not null)
            return PendingRename.Task;
        return RenameFailure is null ? Task.CompletedTask : Task.FromException(RenameFailure);
    }

    /// <inheritdoc/>
    Task IDeleteSceneUseCase.ExecuteAsync(Guid sceneId)
    {
        DeleteRequests.Add(sceneId);
        return DeleteFailure is null ? Task.CompletedTask : Task.FromException(DeleteFailure);
    }
}
