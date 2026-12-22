using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Étape 2 — participants exclus : masque les entrées dont le locuteur est exclu.</summary>
public sealed class ExcludedSpeakersStep : ICleaningStep
{
    /// <inheritdoc/>
    public void Apply(Scene scene, List<CleaningEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.IsHidden || e.ForceShow)
                continue;

            var speaker = e.Entry.Speaker;
            if (speaker is not null && scene.ExcludedSpeakers.Contains(speaker.Key))
                e.Hide(HiddenReason.ExcludedSpeaker);
        }
    }
}
