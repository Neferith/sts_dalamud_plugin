using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Renomme une scène de la bibliothèque (titre et lieu).</summary>
public interface IRenameSceneUseCase
{
    /// <summary>
    /// Flush d'abord, puis lecture. Refuse la scène active (sa copie en mémoire
    /// écraserait la modification) et une scène avec des entrées en attente.
    /// L'absence d'activité est revérifiée juste avant l'écriture. Écriture via la
    /// file, jamais directement par le repository.
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène à renommer.</param>
    /// <param name="title">Nouveau titre.</param>
    /// <param name="place">Nouveau lieu.</param>
    Task ExecuteAsync(Guid sceneId, string title, string place);
}

/// <inheritdoc/>
public sealed class RenameSceneUseCase : IRenameSceneUseCase
{
    private readonly ISceneRepository _repository;
    private readonly ISceneWriteQueue _writeQueue;
    private readonly SceneRecorder _recorder;

    public RenameSceneUseCase(ISceneRepository repository, ISceneWriteQueue writeQueue, SceneRecorder recorder)
    {
        _repository = repository;
        _writeQueue = writeQueue;
        _recorder = recorder;
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(Guid sceneId, string title, string place)
    {
        // Refus synchrone, avant tout await : sa copie en mémoire écraserait la modification.
        if (_recorder.ActiveSceneId == sceneId)
            throw new SceneRefusedException(sceneId, "Cette scène est en cours : arrête-la avant de la renommer.");

        // Flush d'abord : ce qui peut être écrit doit l'être avant toute décision.
        await _writeQueue.FlushAsync();

        var scene = await _repository.LoadSceneAsync(sceneId);
        if (scene is null)
            throw new SceneRefusedException(sceneId, "Cette scène est introuvable : recharge la bibliothèque.");

        if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
            throw new SceneRefusedException(sceneId, "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.");

        // Revérification juste avant l'écriture : la scène a pu devenir active entre-temps.
        if (_recorder.ActiveSceneId == sceneId)
            throw new SceneRefusedException(sceneId, "Cette scène est en cours : arrête-la avant de la renommer.");

        scene.Title = title;
        scene.Place = place;

        // Via la file d'écriture, jamais directement par le repository.
        _writeQueue.EnqueueScene(scene);
        await _writeQueue.FlushAsync();
    }
}
