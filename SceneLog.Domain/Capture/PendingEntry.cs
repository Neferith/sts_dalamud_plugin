using SceneLog.Domain.Models;

namespace SceneLog.Domain.Capture;

/// <summary>
/// Entrée en attente d'écriture avec sa scène. La file conservée au démarrage et
/// à la reprise permet d'écrire plusieurs scènes sans perte.
/// </summary>
/// <param name="SceneId">Identifiant de la scène à laquelle appartient l'entrée.</param>
/// <param name="Entry">Entrée brute à persister.</param>
public sealed record PendingEntry(Guid SceneId, SceneEntry Entry);
