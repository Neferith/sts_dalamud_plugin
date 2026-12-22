using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Termine une scène interrompue sans la reprendre.</summary>
public interface IFinishInterruptedSceneUseCase
{
    /// <summary>
    /// Flush d'abord, puis lecture. Refuse la scène active, une scène déjà Finished
    /// ou une scène avec des entrées en attente. EndedAt = heure de la dernière entrée
    /// (ou StartedAt s'il n'y en a aucune) ; EntryCount et Speakers recalculés.
    /// L'absence d'activité est revérifiée juste avant l'écriture. Écriture via la
    /// file, jamais directement par le repository.
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène à terminer.</param>
    Task ExecuteAsync(Guid sceneId);
}

/// <inheritdoc/>
public sealed class FinishInterruptedSceneUseCase : IFinishInterruptedSceneUseCase
{
    private readonly ISceneRepository _repository;
    private readonly ISceneWriteQueue _writeQueue;
    private readonly SceneRecorder _recorder;

    public FinishInterruptedSceneUseCase(ISceneRepository repository, ISceneWriteQueue writeQueue, SceneRecorder recorder)
    {
        _repository = repository;
        _writeQueue = writeQueue;
        _recorder = recorder;
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(Guid sceneId)
    {
        if (_recorder.ActiveSceneId == sceneId)
            throw new SceneRefusedException(sceneId, "Cette scène est en cours : arrête-la plutôt que de la terminer ici.");

        // Flush d'abord : ce qui peut être écrit doit l'être avant toute décision.
        await _writeQueue.FlushAsync();

        var scene = await _repository.LoadSceneAsync(sceneId);
        if (scene is null)
            throw new SceneRefusedException(sceneId, "Cette scène est introuvable : recharge la bibliothèque.");
        if (scene.Status == SceneStatus.Finished)
            throw new SceneRefusedException(sceneId, "Cette scène est déjà terminée.");

        if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
            throw new SceneRefusedException(sceneId, "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.");

        var entries = await _repository.LoadEntriesAsync(sceneId);

        // EntryCount ne compte jamais les PlaceChange (lot 5.4) ; EndedAt = dernière entrée.
        scene.EntryCount = entries.Entries.Count(e => e.Channel != SceneChannel.PlaceChange);
        scene.Speakers = SceneSpeakers.FromEntries(entries.Entries);
        scene.EndedAt = entries.Entries.Count > 0 ? entries.Entries[^1].At : scene.StartedAt;
        scene.Status = SceneStatus.Finished;

        // Revérification juste avant l'écriture : la scène a pu devenir active entre-temps.
        if (_recorder.ActiveSceneId == sceneId)
            throw new SceneRefusedException(sceneId, "Cette scène est en cours : opération annulée.");

        // Via la file d'écriture, jamais directement par le repository.
        _writeQueue.EnqueueScene(scene);
        await _writeQueue.FlushAsync();
    }
}
