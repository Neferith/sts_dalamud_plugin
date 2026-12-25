using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>
/// Calcule les changements de lieu en dernier : masque ceux sans ligne visible suivante
/// ou dont le lieu est déjà affiché. Les choix manuels restent prioritaires.
/// </summary>
public sealed class PlaceChangeStep : ICleaningStep
{
    /// <inheritdoc/>
    public void Apply(Scene scene, List<CleaningEntry> entries)
    {
        var ordered = entries.OrderBy(e => e.Entry.Id).ToList();
        var lastDisplayed = scene.StartGamePlace;

        for (var i = 0; i < ordered.Count; i++)
        {
            var e = ordered[i];
            if (e.Entry.Channel != SceneChannel.PlaceChange)
                continue;

            if (e.ForceShow)
            {
                lastDisplayed = e.Entry.Text;
                continue;
            }
            if (e.IsHidden)
                continue;

            if (!HasVisibleLineAfter(ordered, i))
            {
                e.Hide(HiddenReason.OrphanPlaceChange);
                continue;
            }

            if (lastDisplayed is not null && e.Entry.Text == lastDisplayed)
            {
                e.Hide(HiddenReason.DuplicatePlaceChange);
                continue;
            }

            lastDisplayed = e.Entry.Text;
        }
    }

    /// <summary>Indique si une ligne visible suit avant le prochain PlaceChange ou la fin.</summary>
    private static bool HasVisibleLineAfter(List<CleaningEntry> ordered, int index)
    {
        for (var j = index + 1; j < ordered.Count; j++)
        {
            if (ordered[j].Entry.Channel == SceneChannel.PlaceChange)
                return false;
            if (!ordered[j].IsHidden)
                return true;
        }
        return false;
    }
}
