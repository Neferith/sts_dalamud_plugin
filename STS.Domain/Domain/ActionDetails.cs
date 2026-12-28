using System.Collections.Generic;

namespace Sts.Domain;

/// <summary>
/// Ce qu'est un jet. Une caractéristique absente n'est pas connue : aucune condition qui la demande n'est remplie.
/// </summary>
/// <param name="TypeId">Identifiant du type d'action.</param>
/// <param name="Values">Identifiant de la valeur, par identifiant de caractéristique.</param>
public sealed record ActionDetails(string TypeId, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>Choisit la valeur d'une caractéristique.</summary>
    /// <param name="characteristicId">Identifiant de la caractéristique.</param>
    /// <param name="valueId">Identifiant de la valeur.</param>
    /// <returns>Une copie du jet avec cette valeur.</returns>
    public ActionDetails With(string characteristicId, string valueId)
        => this with { Values = new Dictionary<string, string>(Values) { [characteristicId] = valueId } };
}
