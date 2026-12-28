using System.Collections.Generic;
using System.Linq;

namespace Sts.Domain;

/// <summary>Jets visés par un effet de trait. Ce qui n'est pas précisé accepte tout.</summary>
/// <param name="TypeId">Identifiant du type d'action demandé, ou null pour tous.</param>
/// <param name="Values">Identifiant de la valeur demandée, par identifiant de caractéristique.</param>
public sealed record ActionCondition(string? TypeId, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>Indique si un jet remplit tous les critères.</summary>
    /// <param name="details">Jet à examiner.</param>
    /// <returns>Vrai si le type et chaque valeur demandée correspondent.</returns>
    public bool Matches(ActionDetails details)
        => (TypeId is null || TypeId == details.TypeId)
        && Values.All(asked => details.Values.TryGetValue(asked.Key, out var actual) && actual == asked.Value);
}
