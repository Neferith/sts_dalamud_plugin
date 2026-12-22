namespace SceneLog.Domain.Models;

/// <summary>
/// Mode de choix des participants d'une scène (lot 5.3) : tout le monde, ou seulement
/// une sélection (le joueur local est dans tous les cas enregistré).
/// </summary>
public enum ParticipantMode
{
    /// <summary>Tous les messages captés sont enregistrés.</summary>
    Everyone,

    /// <summary>Seuls les participants choisis (et le joueur local) sont enregistrés.</summary>
    Selected,
}
