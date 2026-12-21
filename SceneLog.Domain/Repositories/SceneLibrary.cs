using SceneLog.Domain.Models;

namespace SceneLog.Domain.Repositories;

/// <summary>Dossier de scène dont le scene.json est illisible. Jamais écrasé ni supprimé automatiquement.</summary>
/// <param name="SceneId">Identifiant de la scène (nom du dossier).</param>
/// <param name="Error">Raison de l'échec de lecture, pour affichage.</param>
public sealed record UnreadableScene(Guid SceneId, string Error);

/// <summary>
/// Résultat de la liste des scènes : les scènes valides, et les dossiers
/// illisibles qui doivent être signalés sans bloquer les autres.
/// </summary>
/// <param name="Scenes">Scènes lisibles, de la plus récente à la plus ancienne.</param>
/// <param name="Unreadable">Dossiers dont le scene.json est illisible.</param>
public sealed record SceneLibrary(IReadOnlyList<Scene> Scenes, IReadOnlyList<UnreadableScene> Unreadable);
