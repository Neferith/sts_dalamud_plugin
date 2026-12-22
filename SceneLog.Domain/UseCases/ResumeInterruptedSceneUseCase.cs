using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Reprend une scène interrompue (après un crash).</summary>
public interface IResumeInterruptedSceneUseCase
{
    /// <summary>
    /// Flush d'abord, puis lecture. Refuse si la scène est Finished ou s'il lui
    /// reste des entrées en attente d'écriture (risque d'Id en double).
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène à reprendre.</param>
    Task ExecuteAsync(Guid sceneId);
}

/// <inheritdoc/>
public sealed class ResumeInterruptedSceneUseCase : IResumeInterruptedSceneUseCase
{
    private readonly SceneRecorder _recorder;
    private readonly ISceneWriteQueue _writeQueue;
    private readonly ISceneRepository _repository;

    public ResumeInterruptedSceneUseCase(SceneRecorder recorder, ISceneWriteQueue writeQueue, ISceneRepository repository)
    {
        _recorder = recorder;
        _writeQueue = writeQueue;
        _repository = repository;
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(Guid sceneId)
    {
        // Flush d'abord : ce qui peut être écrit doit l'être avant toute décision.
        await _writeQueue.FlushAsync();

        var scene = await _repository.LoadSceneAsync(sceneId);
        if (scene is null)
            throw new SceneRefusedException(sceneId, "Cette scène est introuvable : recharge la bibliothèque.");
        if (scene.Status == SceneStatus.Finished)
            throw new SceneRefusedException(sceneId, "Cette scène est terminée : on ne peut pas la reprendre.");

        // S'il reste des entrées de cette scène en attente, les ré-écrire après une
        // reprise recalculerait les Id : refus pour éviter les doublons.
        if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
            throw new SceneRefusedException(sceneId, "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.");

        var entries = await _repository.LoadEntriesAsync(sceneId);

        // Synchrone : exception directe si l'enregistreur n'est pas idle.
        _recorder.ResumeInterrupted(scene, entries.Entries);
        _writeQueue.EnqueueScene(_recorder.CurrentScene!);
        await _writeQueue.FlushAsync();
    }
}
