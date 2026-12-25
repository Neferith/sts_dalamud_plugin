using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.Reading;

/// <summary>Résultat de la lecture partagée d'une scène par la vue et l'export.</summary>
/// <param name="Scene">Métadonnées — null si la scène n'existe pas (supprimée).</param>
/// <param name="Page">Page du journal lue depuis l'offset demandé.</param>
/// <param name="Pending">Entrées en file pour cette scène, lues avant le disque.</param>
public sealed record SceneReadResult(Scene? Scene, SceneEntriesPage Page, IReadOnlyList<SceneEntry> Pending);

/// <summary>Lecture partagée d'une scène.</summary>
public interface ISceneReader
{
    /// <summary>
    /// Lit une scène sans la modifier en lisant la file avant le disque, afin de ne perdre
    /// aucune entrée écrite entre les lectures. Pour une scène active, utilise la copie
    /// mémoire ; sinon, flush puis disque, car le recorder conserve la dernière scène arrêtée.
    /// </summary>
    Task<SceneReadResult> ReadAsync(Guid sceneId, long offset);
}

/// <inheritdoc/>
public sealed class SceneSnapshotReader : ISceneReader
{
    private readonly ISceneRepository _repository;
    private readonly ISceneWriteQueue _writeQueue;
    private readonly SceneRecorder _recorder;

    public SceneSnapshotReader(ISceneRepository repository, ISceneWriteQueue writeQueue, SceneRecorder recorder)
    {
        _repository = repository;
        _writeQueue = writeQueue;
        _recorder = recorder;
    }

    /// <inheritdoc/>
    public async Task<SceneReadResult> ReadAsync(Guid sceneId, long offset)
    {
        // File d'écriture avant le disque, pour cette scène.
        var pending = _recorder.PeekPending()
            .Where(p => p.SceneId == sceneId)
            .Select(p => p.Entry)
            .ToList();

        var page = await _repository.LoadEntriesPageAsync(sceneId, offset);

        Scene? scene;
        if (_recorder.ActiveSceneId == sceneId)
        {
            // Une scène active peut n'avoir encore aucune donnée sur le disque.
            var mem = _recorder.CurrentScene;
            scene = mem is not null && mem.Id == sceneId ? mem : null;
        }
        else
        {
            // Scène arrêtée : flush puis disque, sans la copie mémoire du recorder.
            await _writeQueue.FlushAsync();
            scene = await _repository.LoadSceneAsync(sceneId);
        }

        return new SceneReadResult(scene, page, pending);
    }
}
