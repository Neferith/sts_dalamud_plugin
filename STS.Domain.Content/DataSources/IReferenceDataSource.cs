using Sts.Domain.DataSource;

namespace Sts.Domain.Content.DataSources;

/// <summary>Accès en lecture et en écriture aux données de référence : types d'action, actions, traits, jobs, compétences.</summary>
public interface IReferenceDataSource : IDataSource
{
    /// <summary>Ajoute ou remplace des éléments, selon leur identifiant. Tout est écrit, ou rien.</summary>
    /// <param name="changes">Éléments à écrire. Une liste vide ne change rien.</param>
    Task SaveAsync(DataModel changes);

    /// <summary>Supprime un élément. Sans effet s'il n'existe pas.</summary>
    /// <typeparam name="T">Sorte d'élément.</typeparam>
    /// <param name="id">Identifiant de l'élément.</param>
    Task DeleteAsync<T>(string id) where T : class, IHasId;
}
