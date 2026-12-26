using SceneLog.Domain.Models;

namespace SceneLog.Domain.Repositories;

/// <summary>
/// Accès au stockage local des scènes, implémenté par le plugin.
/// Le domain ne fait aucune I/O.
/// </summary>
public interface ISceneRepository
{
    /// <summary>
    /// Liste les scènes connues sans bloquer sur les dossiers illisibles, renvoyés
    /// dans <see cref="SceneLibrary.Unreadable"/>.
    /// </summary>
    /// <returns>Les scènes lisibles et les dossiers illisibles.</returns>
    Task<SceneLibrary> ListScenesAsync();

    /// <summary>Charge les métadonnées d'une scène.</summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    /// <returns>La scène, ou null si elle est introuvable.</returns>
    Task<Scene?> LoadSceneAsync(Guid sceneId);

    /// <summary>Charge les entrées valides et compte les lignes invalides ignorées.</summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    /// <returns>Les entrées valides et le nombre de lignes ignorées.</returns>
    Task<SceneEntriesResult> LoadEntriesAsync(Guid sceneId);

    /// <summary>
    /// Lit le journal depuis un offset d'octets sans relire tout le fichier.
    /// L'offset n'avance que sur les lignes terminées ; une dernière ligne valide non
    /// terminée est incluse puis relue et dédupliquée à la fusion.
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    /// <param name="offset">Offset d'octets de départ (0 pour tout lire).</param>
    /// <returns>La page lue et le prochain offset.</returns>
    Task<SceneEntriesPage> LoadEntriesPageAsync(Guid sceneId, long offset);

    /// <summary>Crée ou met à jour les métadonnées d'une scène (écriture atomique).</summary>
    /// <param name="scene">Scène à persister.</param>
    Task SaveSceneAsync(Scene scene);

    /// <summary>Ajoute des entrées à la fin du journal d'une scène (ajout seul, sans réécriture).</summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    /// <param name="entries">Entrées à ajouter, dans l'ordre des Id.</param>
    Task AppendEntriesAsync(Guid sceneId, IReadOnlyList<SceneEntry> entries);

    /// <summary>Supprime une scène et son dossier, sans toucher aux autres.</summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    Task DeleteSceneAsync(Guid sceneId);
}
