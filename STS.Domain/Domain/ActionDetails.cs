using System.Collections.Generic;

namespace Sts.Domain;

/// <summary>
/// Ce qu'est un jet. Une caractéristique absente n'est pas connue : aucune condition qui la demande n'est remplie.
/// </summary>
/// <param name="TypeId">Identifiant du type d'action.</param>
/// <param name="Values">Identifiant de la valeur, par identifiant de caractéristique.</param>
public sealed record ActionDetails(string TypeId, IReadOnlyDictionary<string, string> Values);
