using System.Collections.Generic;
using System.Linq;
using Sts.Domain.DataSource;

namespace Sts.Domain.Repository;

/// <summary>Lit les types d'action, les précisions des actions et les conditions des effets depuis les données.</summary>
internal sealed class ActionDetailsReader(DataModel data)
{
    /// <summary>Types et caractéristiques déclarés.</summary>
    internal ActionCatalog Catalog { get; } = ActionCatalog.From(data);

    /// <summary>Lit des prérequis matériels. Un nom inconnu est ignoré, et jamais pris pour un autre prérequis.</summary>
    /// <param name="names">Noms écrits dans les données.</param>
    internal static IEnumerable<ActionRequirementType> ReadRequirements(IEnumerable<string> names)
        => names.Select(EnumNames.Read<ActionRequirementType>).OfType<ActionRequirementType>();

    /// <summary>Reprend une condition déjà contrôlée.</summary>
    /// <param name="condition">Données, ou null si l'effet n'a pas cette condition.</param>
    internal static ActionCondition? ToCondition(ActionDetailsData? condition)
        => condition is null ? null : new ActionCondition(condition.Type, condition.Values ?? []);

    /// <summary>Lit les précisions d'une action, complétées par les valeurs par défaut de son type.</summary>
    /// <param name="details">Données, ou null si l'action n'a que des contextes.</param>
    /// <param name="problem">Ce qui rend les données illisibles, sinon null.</param>
    /// <returns>Les précisions, ou null si elles sont absentes ou illisibles.</returns>
    internal ActionDetails? ReadDetails(ActionDetailsData? details, out string? problem)
    {
        problem = details is null ? null : Catalog.FindProblem(details);
        if (details is null || problem is not null) return null;
        if (details.Type is null)
        {
            problem = "« type » absent";
            return null;
        }

        return Catalog.Complete(new ActionDetails(details.Type, details.Values ?? []));
    }
}
