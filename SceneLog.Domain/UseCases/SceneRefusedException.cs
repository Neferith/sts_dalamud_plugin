using SceneLog.Domain.Models;

namespace SceneLog.Domain.UseCases;

/// <summary>
/// Refus d'une opération sur une scène. Le message est destiné au joueur (sans
/// identifiant) ; <see cref="SceneId"/> conserve l'identifiant pour le journal.
/// </summary>
public sealed class SceneRefusedException : SceneException
{
    /// <summary>Initialise un refus d'opération sur une scène.</summary>
    /// <param name="sceneId">Identifiant de la scène, conservé pour le journal.</param>
    /// <param name="message">Message destiné au joueur, sans identifiant.</param>
    public SceneRefusedException(Guid sceneId, string message)
        : base(sceneId, message)
    {
    }
}
