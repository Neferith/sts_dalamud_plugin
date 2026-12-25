using SceneLog.Domain.Models;

namespace SceneLog.Domain.Repositories;

/// <summary>
/// Page de lecture incrémentale du journal avec le prochain offset. Une ligne valide
/// non terminée est incluse puis relue et dédupliquée à la fusion.
/// </summary>
/// <param name="Entries">Entrées valides de la page, dans l'ordre des Id.</param>
/// <param name="IgnoredLines">Lignes invalides terminées de la page, hors ligne tronquée non terminée.</param>
/// <param name="NextOffset">Offset d'octets pour la page suivante.</param>
public sealed record SceneEntriesPage(IReadOnlyList<SceneEntry> Entries, int IgnoredLines, long NextOffset);
