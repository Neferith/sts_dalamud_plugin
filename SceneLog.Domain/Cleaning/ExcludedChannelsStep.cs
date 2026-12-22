using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Étape 3 — canaux exclus : masque les entrées dont le canal est exclu de la scène.</summary>
public sealed class ExcludedChannelsStep : ICleaningStep
{
    /// <inheritdoc/>
    public void Apply(Scene scene, List<CleaningEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.IsHidden || e.ForceShow)
                continue;

            if (scene.ExcludedChannels.Contains(e.Entry.Channel))
                e.Hide(HiddenReason.ExcludedChannel);
        }
    }
}
