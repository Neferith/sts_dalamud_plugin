using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Modifie les métadonnées de lecture d'une scène.</summary>
public interface IUpdateSceneReadingUseCase
{
    /// <summary>
    /// Applique une modification de lecture sans toucher à entries.jsonl, une par une
    /// pour ne pas perdre les clics rapides. Sur une scène active, revérifie Id et statut
    /// sous le verrou ; sinon, suit le chemin flush, lecture disque, revérifications et
    /// écriture via la file.
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    /// <param name="update">Modification à appliquer (champs de lecture uniquement).</param>
    /// <returns>La scène mise à jour (copie), pour recalculer la vue sans relire le journal.</returns>
    Task<Scene> ExecuteAsync(Guid sceneId, Action<Scene> update);
}

/// <inheritdoc/>
public sealed class UpdateSceneReadingUseCase : IUpdateSceneReadingUseCase
{
    private readonly ISceneRepository _repository;
    private readonly ISceneWriteQueue _writeQueue;
    private readonly SceneRecorder _recorder;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public UpdateSceneReadingUseCase(ISceneRepository repository, ISceneWriteQueue writeQueue, SceneRecorder recorder)
    {
        _repository = repository;
        _writeQueue = writeQueue;
        _recorder = recorder;
    }

    /// <inheritdoc/>
    public async Task<Scene> ExecuteAsync(Guid sceneId, Action<Scene> update)
    {
        // Une modification à la fois : deux clics rapides ne doivent pas se perdre.
        await _semaphore.WaitAsync();
        try
        {
            if (_recorder.ActiveSceneId == sceneId)
            {
                // Id et statut revérifiés sous le verrou, car la scène a pu changer.
                _recorder.UpdateCurrentScene(s =>
                {
                    SceneReadingModifiers.EnsureActiveScene(s, sceneId);
                    update(s);
                });
                var copy = _recorder.CurrentScene!;
                _writeQueue.EnqueueScene(copy);
                return copy;
            }

            // Flush d'abord : ce qui peut être écrit doit l'être avant toute décision.
            await _writeQueue.FlushAsync();

            var scene = await _repository.LoadSceneAsync(sceneId);
            if (scene is null)
                throw new SceneRefusedException(sceneId, "Cette scène est introuvable : recharge la bibliothèque.");

            // Des entrées en file écriraient ensuite une copie qui écraserait la modification.
            if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
                throw new SceneRefusedException(sceneId, "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.");

            // Revérification juste avant l'écriture : la scène a pu devenir active.
            if (_recorder.ActiveSceneId == sceneId)
                throw new SceneRefusedException(sceneId, "Cette scène est en cours : réessaye dans un instant.");

            update(scene);

            _writeQueue.EnqueueScene(scene);
            await _writeQueue.FlushAsync();
            return scene;
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
