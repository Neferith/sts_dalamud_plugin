using Sts.Domain.Content.DataSources;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;

namespace Sts.Domain.Content.UseCases;

/// <summary>Issue d'une demande de changement.</summary>
public enum ReferenceChangeStatus
{
    /// <summary>Changement écrit.</summary>
    Done,
    /// <summary>Aucun élément n'a cet identifiant.</summary>
    NotFound,
    /// <summary>L'identifiant est déjà pris.</summary>
    Duplicate,
    /// <summary>Le changement rendrait les données incohérentes.</summary>
    Refused,
}

/// <summary>Résultat d'une demande de changement.</summary>
/// <param name="Status">Issue de la demande.</param>
/// <param name="Problems">Motifs d'un refus, vide sinon.</param>
public sealed record ReferenceChangeResult(ReferenceChangeStatus Status, IReadOnlyList<string> Problems)
{
    internal static ReferenceChangeResult Of(ReferenceChangeStatus status) => new(status, []);
}

/// <summary>Crée un élément de référence.</summary>
/// <typeparam name="T">Sorte d'élément.</typeparam>
public interface ICreateReferenceItemUseCase<T> where T : class, IHasId
{
    /// <summary>Crée l'élément s'il est cohérent et si son identifiant est libre.</summary>
    /// <param name="item">Élément à créer.</param>
    /// <returns>L'issue de la demande.</returns>
    Task<ReferenceChangeResult> ExecuteAsync(T item);
}

/// <summary>Remplace un élément de référence.</summary>
/// <typeparam name="T">Sorte d'élément.</typeparam>
public interface IUpdateReferenceItemUseCase<T> where T : class, IHasId
{
    /// <summary>Remplace l'élément s'il existe et si les données restent cohérentes.</summary>
    /// <param name="id">Identifiant de l'élément. Il l'emporte sur celui de <paramref name="item"/>.</param>
    /// <param name="item">Nouveau contenu.</param>
    /// <returns>L'issue de la demande.</returns>
    Task<ReferenceChangeResult> ExecuteAsync(string id, T item);
}

/// <summary>Supprime un élément de référence.</summary>
/// <typeparam name="T">Sorte d'élément.</typeparam>
public interface IDeleteReferenceItemUseCase<T> where T : class, IHasId
{
    /// <summary>Supprime l'élément si rien ne l'utilise.</summary>
    /// <param name="id">Identifiant de l'élément.</param>
    /// <returns>L'issue de la demande.</returns>
    Task<ReferenceChangeResult> ExecuteAsync(string id);
}

/// <inheritdoc cref="ICreateReferenceItemUseCase{T}"/>
public sealed class CreateReferenceItemUseCase<T>(IReferenceDataSource source) : ICreateReferenceItemUseCase<T>
    where T : class, IHasId
{
    /// <inheritdoc/>
    public async Task<ReferenceChangeResult> ExecuteAsync(T item)
    {
        var data = source.Load();
        var items = data.ListOf<T>();
        if (items.Any(known => known.Id == item.Id))
            return ReferenceChangeResult.Of(ReferenceChangeStatus.Duplicate);

        return await ReferenceChange.ApplyAsync(data, () => items.Add(item), () => source.SaveOneAsync(item));
    }
}

/// <inheritdoc cref="IUpdateReferenceItemUseCase{T}"/>
public sealed class UpdateReferenceItemUseCase<T>(IReferenceDataSource source) : IUpdateReferenceItemUseCase<T>
    where T : class, IHasId
{
    /// <inheritdoc/>
    public async Task<ReferenceChangeResult> ExecuteAsync(string id, T item)
    {
        var data = source.Load();
        var items = data.ListOf<T>();
        var index = items.FindIndex(known => known.Id == id);
        if (index < 0) return ReferenceChangeResult.Of(ReferenceChangeStatus.NotFound);

        item.Id = id;
        return await ReferenceChange.ApplyAsync(data, () => items[index] = item, () => source.SaveOneAsync(item));
    }
}

/// <inheritdoc cref="IDeleteReferenceItemUseCase{T}"/>
public sealed class DeleteReferenceItemUseCase<T>(IReferenceDataSource source) : IDeleteReferenceItemUseCase<T>
    where T : class, IHasId
{
    /// <inheritdoc/>
    public async Task<ReferenceChangeResult> ExecuteAsync(string id)
    {
        var data = source.Load();
        var items = data.ListOf<T>();
        if (items.All(known => known.Id != id)) return ReferenceChangeResult.Of(ReferenceChangeStatus.NotFound);

        return await ReferenceChange.ApplyAsync(
            data, () => items.RemoveAll(known => known.Id == id), () => source.DeleteAsync<T>(id));
    }
}

/// <summary>Étapes communes aux trois changements.</summary>
internal static class ReferenceChange
{
    /// <summary>
    /// Fait le changement en mémoire, puis l'écrit s'il n'apporte aucun problème.
    /// Un problème déjà présent ne bloque pas les autres changements.
    /// </summary>
    internal static async Task<ReferenceChangeResult> ApplyAsync(DataModel data, Action change, Func<Task> writeAsync)
    {
        var before = ReferenceDataRules.FindProblems(data);
        change();
        var problems = ReferenceDataRules.FindProblems(data).Except(before).ToList();
        if (problems.Count > 0) return new(ReferenceChangeStatus.Refused, problems);

        await writeAsync();
        return ReferenceChangeResult.Of(ReferenceChangeStatus.Done);
    }

    /// <summary>Écrit un seul élément.</summary>
    internal static Task SaveOneAsync<T>(this IReferenceDataSource source, T item) where T : class, IHasId
    {
        var changes = new DataModel();
        changes.ListOf<T>().Add(item);
        return source.SaveAsync(changes);
    }
}
