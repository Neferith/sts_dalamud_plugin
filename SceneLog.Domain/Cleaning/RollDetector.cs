using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Détection des jets : canal Random, ou texte commençant par « [STS] ».</summary>
public static class RollDetector
{
    /// <summary>Préfixe des jets STS postés dans le chat.</summary>
    public const string StsPrefix = "[STS]";

    /// <summary>Indique si une entrée est un jet. Un changement de lieu n'en est jamais un.</summary>
    public static bool IsRoll(SceneEntry entry)
        => IsRoll(entry.Channel, entry.Text);

    /// <summary>
    /// Indique si un couple (canal, texte) est un jet — surcharge partagée par la
    /// fenêtre de lecture, qui travaille sur des lignes et non des entrées (lot 8.3).
    /// </summary>
    public static bool IsRoll(SceneChannel channel, string text)
        => channel != SceneChannel.PlaceChange
           && (channel == SceneChannel.Random || text.StartsWith(StsPrefix, StringComparison.Ordinal));
}
