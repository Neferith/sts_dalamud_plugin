using SceneLog.Domain.Repositories;

namespace SceneLog.Domain.UseCases;

/// <summary>Liste les scènes et les dossiers illisibles depuis le repository.</summary>
public interface IListScenesUseCase
{
    /// <summary>Retourne la bibliothèque complète, sans filtre supplémentaire.</summary>
    Task<SceneLibrary> ExecuteAsync();
}

/// <inheritdoc/>
public sealed class ListScenesUseCase : IListScenesUseCase
{
    private readonly ISceneRepository _repository;

    /// <summary>Initialise le use case avec le repository.</summary>
    public ListScenesUseCase(ISceneRepository repository) => _repository = repository;

    /// <inheritdoc/>
    public Task<SceneLibrary> ExecuteAsync() => _repository.ListScenesAsync();
}
