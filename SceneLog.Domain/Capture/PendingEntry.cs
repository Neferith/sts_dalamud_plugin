using SceneLog.Domain.Models;

namespace SceneLog.Domain.Capture;

/// <summary>
/// Entrée en attente d'écriture, avec l'identifiant de sa scène d'appartenance.
/// La file d'écriture n'est jamais vidée au démarrage ou à la reprise : chaque
/// élément garde sa scène, ce qui permet d'écrire plusieurs scènes sans perte.
/// </summary>
/// <param name="SceneId">Identifiant de la scène à laquelle appartient l'entrée.</param>
/// <param name="Entry">Entrée brute à persister.</param>
public sealed record PendingEntry(Guid SceneId, SceneEntry Entry);
