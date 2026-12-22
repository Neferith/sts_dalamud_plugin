using SceneLog.Domain.Models;

namespace SceneLog.Domain.Repositories;

/// <summary>
/// Page de lecture incrémentale du journal (lot 6.1) : les entrées lues depuis un
/// offset d'octets, et le prochain offset. L'offset n'avance que sur les lignes
/// terminées par « \n » : une dernière ligne valide non terminée est incluse mais
/// sera relue à la page suivante (dédupliquée par Id à la fusion).
/// </summary>
/// <param name="Entries">Entrées valides de la page, dans l'ordre des Id.</param>
/// <param name="IgnoredLines">Lignes invalides TERMINÉES de la page (une ligne tronquée non terminée n'est pas comptée).</param>
/// <param name="NextOffset">Offset d'octets pour la page suivante.</param>
public sealed record SceneEntriesPage(IReadOnlyList<SceneEntry> Entries, int IgnoredLines, long NextOffset);
