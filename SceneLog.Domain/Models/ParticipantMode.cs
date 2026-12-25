namespace SceneLog.Domain.Models;

/// <summary>
/// Mode de choix des participants : tout le monde ou une sélection.
/// Le joueur local est toujours enregistré.
/// </summary>
public enum ParticipantMode
{
    /// <summary>Tous les messages captés sont enregistrés.</summary>
    Everyone,

    /// <summary>Seuls les participants choisis (et le joueur local) sont enregistrés.</summary>
    Selected,
}
