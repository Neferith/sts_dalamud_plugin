using SceneLog.Domain.Models;

namespace SceneLog.Domain.Repositories;

/// <summary>
/// Résultat de la lecture des entrées d'une scène.
/// </summary>
/// <param name="Entries">Entrées valides, dans l'ordre des Id.</param>
/// <param name="IgnoredLines">Nombre de lignes ignorées (invalides ou tronquées), pour affichage.</param>
public sealed record SceneEntriesResult(IReadOnlyList<SceneEntry> Entries, int IgnoredLines);
