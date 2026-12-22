using SceneLog.Domain.Capture;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Supprime une scène de la bibliothèque.</summary>
public interface IDeleteSceneUseCase
{
    /// <summary>
    /// Refuse la scène active et une scène avec des entrées en attente, puis délègue
    /// au writer, qui **revérifie dans son sémaphore** avant de supprimer (métadonnées
    /// en attente retirées, dossier supprimé via le repository).
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène à supprimer.</param>
    Task ExecuteAsync(Guid sceneId);
}

/// <inheritdoc/>
public sealed class DeleteSceneUseCase : IDeleteSceneUseCase
{
    private readonly ISceneWriteQueue _writeQueue;
    private readonly SceneRecorder _recorder;

    public DeleteSceneUseCase(ISceneWriteQueue writeQueue, SceneRecorder recorder)
    {
        _writeQueue = writeQueue;
        _recorder = recorder;
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(Guid sceneId)
    {
        // Refus synchrones, avant tout await. Le writer revérifie dans son sémaphore.
        if (_recorder.ActiveSceneId == sceneId)
            throw new SceneRefusedException(sceneId, "Cette scène est en cours : arrête-la avant de la supprimer.");

        if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
            throw new SceneRefusedException(sceneId, "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.");

        await _writeQueue.DeleteSceneAsync(sceneId);
    }
}
