using SceneLog.Domain.Models;

namespace SceneLog.Domain.Repositories;

/// <summary>
/// Accès au stockage local des scènes. L'implémentation fichier est fournie
/// par le plugin (lot 2) ; le domain ne fait aucune I/O.
/// </summary>
public interface ISceneRepository
{
    /// <summary>
    /// Liste les scènes connues. Les dossiers au scene.json illisible ne bloquent
    /// pas les autres : ils sont renvoyés dans <see cref="SceneLibrary.Unreadable"/>.
    /// </summary>
    /// <returns>Les scènes lisibles et les dossiers illisibles.</returns>
    Task<SceneLibrary> ListScenesAsync();

    /// <summary>Charge les métadonnées d'une scène.</summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    /// <returns>La scène, ou null si elle est introuvable.</returns>
    Task<Scene?> LoadSceneAsync(Guid sceneId);

    /// <summary>
    /// Charge les entrées brutes d'une scène. Les lignes invalides sont sautées
    /// et comptées dans <see cref="SceneEntriesResult.IgnoredLines"/>.
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène.</param>
    /// <returns>Les entrées valides et le nombre de lignes ignorées.</returns>
    Task<SceneEntriesResult> LoadEntriesAsync(Guid sceneId);

    /// <summary>
    /// Lecture INCRÉMENTALE du journal depuis un offset d'octets (lot 6.1) : ne relit
    /// pas tout le fichier à chaque rafraîchissement. L'offset n'avance que sur les
    /// lignes terminées par « \n » ; une dernière ligne valide non terminée est incluse
    /// mais relue à la page suivante (dédupliquée par Id à la fusion).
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
