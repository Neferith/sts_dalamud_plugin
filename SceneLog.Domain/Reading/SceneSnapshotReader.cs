using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.Reading;

/// <summary>
/// Résultat de la lecture partagée d'une scène (vue lecture + export, lot 7.2).
/// </summary>
/// <param name="Scene">Métadonnées — null si la scène n'existe pas (supprimée).</param>
/// <param name="Page">Page du journal lue depuis l'offset demandé.</param>
/// <param name="Pending">Entrées en file d'écriture pour CETTE scène (lues AVANT le disque).</param>
public sealed record SceneReadResult(Scene? Scene, SceneEntriesPage Page, IReadOnlyList<SceneEntry> Pending);

/// <summary>Lecture partagée d'une scène (lot 7.2).</summary>
public interface ISceneReader
{
    /// <summary>
    /// Lit une scène. Règles COMMUNES à SceneWindow et à l'export :
    /// 1. PeekPending AVANT le disque — une entrée écrite entre les deux lectures
    ///    ne doit pas disparaître ;
    /// 2. métadonnées = copie mémoire SEULEMENT si la scène est ACTIVE (le recorder
    ///    garde la dernière scène arrêtée, dont la copie masquerait le disque),
    ///    sinon flush puis disque ;
    /// 3. aucune modification de la scène.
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
        // 1. File d'écriture AVANT le disque, pour CETTE scène.
        var pending = _recorder.PeekPending()
            .Where(p => p.SceneId == sceneId)
            .Select(p => p.Entry)
            .ToList();

        // 2. Disque, page incrémentale depuis l'offset.
        var page = await _repository.LoadEntriesPageAsync(sceneId, offset);

        // 3. Métadonnées.
        Scene? scene;
        if (_recorder.ActiveSceneId == sceneId)
        {
            // Scène ACTIVE : copie mémoire (une scène qui vient de démarrer n'a
            // peut-être rien sur le disque).
            var mem = _recorder.CurrentScene;
            scene = mem is not null && mem.Id == sceneId ? mem : null;
        }
        else
        {
            // Scène arrêtée : flush, puis disque (la copie mémoire du recorder,
            // qui garde la dernière scène, masquerait les modifications écrites).
            await _writeQueue.FlushAsync();
            scene = await _repository.LoadSceneAsync(sceneId);
        }

        return new SceneReadResult(scene, page, pending);
    }
}
