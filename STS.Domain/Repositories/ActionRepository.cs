using System.Collections.Generic;
using System.Linq;
using Sts.Domain.DataSource;
using Sts.Domain;
using STS.Domain;

namespace Sts.Domain.Repository;

/// <summary>
/// Contrat d'accès aux actions de jet prédéfinies.
/// </summary>
public interface ActionRepository
{
    /// <summary>Types d'action et caractéristiques déclarés dans les règles.</summary>
    ActionCatalog Catalog { get; }

    /// <summary>Retourne toutes les actions prédéfinies.</summary>
    IReadOnlyList<RollAction> GetAll();

    /// <summary>Retourne une action prédéfinie par son identifiant, ou null.</summary>
    RollAction? GetById(string id);
}

/// <summary>
/// Implémentation par défaut de <see cref="ActionRepository"/>.
/// Charge les actions prédéfinies depuis les règles et les conserve en cache mémoire.
/// </summary>
public class DefaultActionRepository : ActionRepository
{
    private readonly IReadOnlyList<RollAction> _cache;

    /// <summary>Charge les actions.</summary>
    /// <param name="dataSource">Source des données.</param>
    /// <param name="logger">Reçoit les précisions illisibles, qui sont ignorées.</param>
    public DefaultActionRepository(IDataSource dataSource, IStsLogger? logger = null)
    {
        var data = dataSource.Load();
        var reader = new ActionDetailsReader(data);
        Catalog = reader.Catalog;
        _cache = data.Actions
            .Select(action => MapAction(action, reader, logger ?? NullStsLogger.Instance))
            .ToList();
    }

    /// <inheritdoc/>
    public ActionCatalog Catalog { get; }

    /// <inheritdoc/>
    public IReadOnlyList<RollAction> GetAll() => _cache;

    /// <inheritdoc/>
    public RollAction? GetById(string id)
        => _cache.FirstOrDefault(a => a.Id == id);

    private static RollAction MapAction(ActionData data, ActionDetailsReader reader, IStsLogger logger)
    {
        var details = reader.ReadDetails(data.Details, out var problem);
        if (problem is not null)
            logger.Warning("[STS] Précisions ignorées sur l'action {0} : {1}.", data.Id, problem);

        return new RollAction
        {
            Id = data.Id,
            Name = data.Name,
            Contexts = data.Contexts,
            Details = details,
            Requirements = data.Requirements
                .Select(ActionDetailsReader.ReadRequirement)
                .Union(reader.Catalog.FindType(details?.TypeId)?.Requirements ?? [])
                .ToList(),
            IsPredefined = true,
        };
    }
}
