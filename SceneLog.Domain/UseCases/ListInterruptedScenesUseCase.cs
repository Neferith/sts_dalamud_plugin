using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;

namespace SceneLog.Domain.UseCases;

/// <summary>Liste les scènes interrompues (non terminées), hors scène active.</summary>
public interface IListInterruptedScenesUseCase
{
    /// <summary>
    /// Retourne les scènes dont le statut est différent de Finished, en excluant
    /// la scène active de l'enregistreur (qui n'est pas interrompue).
    /// </summary>
    Task<IReadOnlyList<Scene>> ExecuteAsync();
}

/// <inheritdoc/>
public sealed class ListInterruptedScenesUseCase : IListInterruptedScenesUseCase
{
    private readonly ISceneRepository _repository;
    private readonly SceneRecorder _recorder;

    public ListInterruptedScenesUseCase(ISceneRepository repository, SceneRecorder recorder)
    {
        _repository = repository;
        _recorder = recorder;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Scene>> ExecuteAsync()
    {
        var library = await _repository.ListScenesAsync();
        var activeId = _recorder.ActiveSceneId;

        return library.Scenes
            .Where(s => s.Status != SceneStatus.Finished)
            .Where(s => s.Id != activeId)
            .ToList();
    }
}
