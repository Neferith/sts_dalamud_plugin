using SceneLog.Domain.Models;

namespace SceneLog.Domain.Services;

/// <summary>
/// File d'écriture des scènes : métadonnées en attente et flush disque.
/// Implémentée par le plugin (SceneWriter) ; le domain ne fait aucune I/O.
/// </summary>
public interface ISceneWriteQueue
{
    /// <summary>
    /// Met les métadonnées d'une scène en attente d'écriture. Seule la dernière
    /// version envoyée pour une scène est conservée. En cas d'échec, la scène
    /// reste en attente et sera réessayée au cycle suivant.
    /// </summary>
    /// <param name="scene">Instantané des métadonnées (ne plus modifier ensuite).</param>
    void EnqueueScene(Scene scene);

    /// <summary>
    /// Lance un cycle d'écriture en arrière-plan : entrées puis métadonnées.
    /// Aucune I/O ne s'exécute sur le fil de l'appelant.
    /// </summary>
    Task FlushAsync();

    /// <summary>Dernière erreur d'écriture rencontrée, null si le dernier cycle a réussi. Pour affichage.</summary>
    string? LastError { get; }

    /// <summary>
    /// Supprime une scène : vérifie **dans le sémaphore du writer** qu'elle n'est ni
    /// active ni avec des entrées en attente (exception sinon), retire ses métadonnées
    /// en attente, puis supprime son dossier via le repository. Aucune I/O sur le fil
    /// de l'appelant.
    /// </summary>
    /// <param name="sceneId">Identifiant de la scène à supprimer.</param>
    Task DeleteSceneAsync(Guid sceneId);
}
