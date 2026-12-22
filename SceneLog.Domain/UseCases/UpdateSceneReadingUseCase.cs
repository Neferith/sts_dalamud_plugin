using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Modifie les métadonnées de lecture d'une scène (lot 6.2).</summary>
public interface IUpdateSceneReadingUseCase
{
    /// <summary>
    /// Applique une modification de LECTURE à une scène. Ne touche qu'à Overrides,
    /// ExcludedSpeakers, ExcludedChannels, Aliases et Cleaning (discipline de l'action) :
    /// entries.jsonl n'est jamais modifié. Modifications exécutées UNE PAR UNE (deux
    /// clics rapides ne se perdent pas).
    /// Scène active : UpdateCurrentScene puis EnqueueScene, Id et statut revérifiés
    /// SOUS le verrou. Autre scène : même chemin que RenameSceneUseCase (flush, lecture
    /// disque, revérifications, EnqueueScene, flush).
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
                // Scène active : UpdateCurrentScene puis EnqueueScene. Id et statut
                // revérifiés SOUS le verrou : la scène a pu changer entre-temps.
                _recorder.UpdateCurrentScene(s =>
                {
                    SceneReadingModifiers.EnsureActiveScene(s, sceneId);
                    update(s);
                });
                var copy = _recorder.CurrentScene!;
                _writeQueue.EnqueueScene(copy);
                return copy;
            }

            // Autre scène : même chemin que RenameSceneUseCase.
            // Flush d'abord : ce qui peut être écrit doit l'être avant toute décision.
            await _writeQueue.FlushAsync();

            var scene = await _repository.LoadSceneAsync(sceneId);
            if (scene is null)
                throw new SceneRefusedException(sceneId, "Cette scène est introuvable : recharge la bibliothèque.");

            // Refus si des entrées sont encore en file : la copie fraîche que le writer
            // déposerait après leur écriture écraserait la modification.
            if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
                throw new SceneRefusedException(sceneId, "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.");

            // Revérification juste avant l'écriture : la scène a pu devenir active.
            if (_recorder.ActiveSceneId == sceneId)
                throw new SceneRefusedException(sceneId, "Cette scène est en cours : réessaye dans un instant.");

            update(scene);

            // Via la file d'écriture, jamais directement par le repository.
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
