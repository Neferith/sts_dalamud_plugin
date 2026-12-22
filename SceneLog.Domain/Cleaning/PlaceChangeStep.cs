using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>
/// Étape PlaceChange (lot 5.4), calculée EN DERNIER, après les choix manuels et toutes
/// les étapes de masquage : un changement de lieu est masqué s'il n'est suivi d'AUCUNE
/// ligne visible avant le PlaceChange suivant ou la fin (orphelin), ou si son lieu est
/// déjà le dernier affiché (<see cref="Scene.StartGamePlace"/> au départ). Le choix
/// manuel reste prioritaire (Show garde visible, Hide garde masqué).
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

            // Choix manuel prioritaire : « Show » garde visible (et affiche le lieu),
            // « Hide » (déjà masqué) reste masqué.
            if (e.ForceShow)
            {
                lastDisplayed = e.Entry.Text;
                continue;
            }
            if (e.IsHidden)
                continue;

            // Règle 1 : au moins une ligne visible avant le PlaceChange suivant ou la fin.
            if (!HasVisibleLineAfter(ordered, i))
            {
                e.Hide(HiddenReason.OrphanPlaceChange);
                continue;
            }

            // Règle 2 : lieu déjà affiché.
            if (lastDisplayed is not null && e.Entry.Text == lastDisplayed)
            {
                e.Hide(HiddenReason.DuplicatePlaceChange);
                continue;
            }

            lastDisplayed = e.Entry.Text;
        }
    }

    /// <summary>
    /// Vrai si une entrée non masquée (donc une ligne visible) suit l'entrée d'index
    /// <paramref name="index"/>, avant le prochain PlaceChange ou la fin.
    /// </summary>
    private static bool HasVisibleLineAfter(List<CleaningEntry> ordered, int index)
    {
        for (var j = index + 1; j < ordered.Count; j++)
        {
            if (ordered[j].Entry.Channel == SceneChannel.PlaceChange)
                return false; // PlaceChange suivant : zone terminée sans ligne visible.
            if (!ordered[j].IsHidden)
                return true;
        }
        return false;
    }
}
