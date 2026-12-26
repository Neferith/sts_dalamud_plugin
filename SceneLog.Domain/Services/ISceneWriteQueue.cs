using SceneLog.Domain.Models;

namespace SceneLog.Domain.Services;

/// <summary>
/// File d'écriture des scènes, implémentée par le plugin.
/// Le domain ne fait aucune I/O.
/// </summary>
public interface ISceneWriteQueue : IWriteStatus
{
    /// <summary>
    /// Met les métadonnées en attente en ne conservant que la dernière version par scène.
    /// En cas d'échec, la scène reste en attente pour le cycle suivant.
    /// </summary>
    /// <param name="scene">Instantané des métadonnées à ne plus modifier ensuite.</param>
    void EnqueueScene(Scene scene);

    /// <summary>
    /// Lance un cycle d'écriture en arrière-plan, entrées puis métadonnées.
    /// Aucune I/O sur le fil de l'appelant.
    /// </summary>
    Task FlushAsync();

    /// <summary>
    /// Supprime une scène après avoir vérifié dans le sémaphore du writer qu'elle n'est
    /// ni active ni avec des entrées en attente. Retire ses métadonnées en attente puis
    /// son dossier, sans I/O sur le fil de l'appelant.
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène à supprimer.</param>
    Task DeleteSceneAsync(Guid sceneId);
}
