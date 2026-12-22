using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Détection des jets : canal Random, ou texte commençant par « [STS] ».</summary>
public static class RollDetector
{
    /// <summary>Préfixe des jets STS postés dans le chat.</summary>
    public const string StsPrefix = "[STS]";

    /// <summary>Indique si une entrée est un jet. Un changement de lieu n'en est jamais un.</summary>
    public static bool IsRoll(SceneEntry entry)
        => entry.Channel != SceneChannel.PlaceChange
           && (entry.Channel == SceneChannel.Random || entry.Text.StartsWith(StsPrefix, StringComparison.Ordinal));
}
