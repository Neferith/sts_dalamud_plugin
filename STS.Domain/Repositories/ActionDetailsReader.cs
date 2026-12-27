using Sts.Domain.DataSource;

namespace Sts.Domain.Repository;

/// <summary>Lit les types d'action, les précisions des actions et les conditions des effets depuis les données.</summary>
internal sealed class ActionDetailsReader(DataModel data)
{
    /// <summary>Types et caractéristiques déclarés.</summary>
    internal ActionCatalog Catalog { get; } = ActionCatalog.From(data);

    /// <summary>Lit un prérequis matériel.</summary>
    internal static ActionRequirementType ReadRequirement(string value) => value switch
    {
        "Weapon" => ActionRequirementType.Weapon,
        _ => ActionRequirementType.Weapon,
    };

    /// <summary>Lit les précisions d'une action, complétées par les valeurs par défaut de son type.</summary>
    /// <param name="details">Données, ou null si l'action n'a que des contextes.</param>
    /// <param name="problem">Ce qui rend les données illisibles, sinon null.</param>
    /// <returns>Les précisions, ou null si elles sont absentes ou illisibles.</returns>
    internal ActionDetails? ReadDetails(ActionDetailsData? details, out string? problem)
    {
        var condition = ReadCondition(details, out problem);
        if (condition is null) return null;
        if (condition.TypeId is null)
        {
            problem = "« type » absent";
            return null;
        }

        return Catalog.Complete(new ActionDetails(condition.TypeId, condition.Values));
    }

    /// <summary>Lit une condition d'effet.</summary>
    /// <param name="condition">Données, ou null si l'effet n'a pas cette condition.</param>
    /// <param name="problem">Ce qui rend les données illisibles, sinon null.</param>
    /// <returns>La condition, ou null si elle est absente ou illisible.</returns>
    internal ActionCondition? ReadCondition(ActionDetailsData? condition, out string? problem)
    {
        problem = condition is null ? null : Catalog.FindProblem(condition);
        return condition is null || problem is not null
            ? null
            : new ActionCondition(condition.Type, condition.Values ?? []);
    }
}
