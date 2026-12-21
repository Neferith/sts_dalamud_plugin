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
