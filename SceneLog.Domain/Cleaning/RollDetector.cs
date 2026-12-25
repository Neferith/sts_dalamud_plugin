using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Détection des jets : canal Random ou préfixe « [STS] », hors PlaceChange.</summary>
public static class RollDetector
{
    /// <summary>Préfixe des jets STS postés dans le chat.</summary>
    public const string StsPrefix = "[STS]";

    /// <summary>Indique si une entrée est un jet.</summary>
    public static bool IsRoll(SceneEntry entry)
        => IsRoll(entry.Channel, entry.Text);

    /// <summary>Indique si un couple (canal, texte) est un jet.</summary>
    public static bool IsRoll(SceneChannel channel, string text)
        => channel != SceneChannel.PlaceChange
           && (channel == SceneChannel.Random || text.StartsWith(StsPrefix, StringComparison.Ordinal));
}
