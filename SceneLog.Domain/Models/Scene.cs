namespace SceneLog.Domain.Models;

/// <summary>
/// Métadonnées et réglages d'une scène, SANS les entrées (stockées à part).
/// </summary>
public sealed class Scene
{
    /// <summary>Version du schéma de sérialisation.</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Identifiant unique de la scène.</summary>
    public Guid Id { get; set; }

    /// <summary>Titre de la scène.</summary>
    public string Title { get; set; } = "";

    /// <summary>Lieu de la scène.</summary>
    public string Place { get; set; } = "";

    /// <summary>Lieu du JEU au démarrage (lot 5.4), distinct de <see cref="Place"/> que le joueur peut modifier. Null dans les anciens fichiers.</summary>
    public string? StartGamePlace { get; set; }

    /// <summary>Début de la scène.</summary>
    public DateTimeOffset StartedAt { get; set; }

    /// <summary>Fin de la scène, null tant qu'elle n'est pas terminée.</summary>
    public DateTimeOffset? EndedAt { get; set; }

    /// <summary>État de la scène.</summary>
    public SceneStatus Status { get; set; }

    /// <summary>Nombre d'entrées enregistrées.</summary>
    public int EntryCount { get; set; }

    /// <summary>Participants ayant parlé dans la scène.</summary>
    public List<Speaker> Speakers { get; set; } = [];

    /// <summary>Clés (<see cref="Speaker.Key"/>) des participants masqués dans la vue nettoyée.</summary>
    public HashSet<string> ExcludedSpeakers { get; set; } = [];

    /// <summary>Canaux masqués dans la vue nettoyée. Vide par défaut (tout est visible).</summary>
    public HashSet<SceneChannel> ExcludedChannels { get; set; } = [];

    /// <summary>Mode de choix des participants. Everyone par défaut (anciens fichiers inclus).</summary>
    public ParticipantMode ParticipantMode { get; set; } = ParticipantMode.Everyone;

    /// <summary>Participants choisis en mode Selected. Le joueur local est toujours enregistré.</summary>
    public List<Speaker> SelectedParticipants { get; set; } = [];

    /// <summary>Alias d'affichage : clé du locuteur → nom affiché.</summary>
    public Dictionary<string, string> Aliases { get; set; } = [];

    /// <summary>Choix manuels de visibilité : Id d'entrée → masquer/afficher.</summary>
    public Dictionary<int, EntryOverride> Overrides { get; set; } = [];

    /// <summary>Options de nettoyage de la scène.</summary>
    public CleaningOptions Cleaning { get; set; } = new();
}
