using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Étape 1 — choix manuel : « Hide » masque, « Show » garde le texte brut et saute les étapes de masquage automatique.</summary>
public sealed class ManualOverrideStep : ICleaningStep
{
    /// <inheritdoc/>
    public void Apply(Scene scene, List<CleaningEntry> entries)
    {
        foreach (var e in entries)
        {
            if (!scene.Overrides.TryGetValue(e.Entry.Id, out var choice))
                continue;

            if (choice == EntryOverride.Hide)
                e.Hide(HiddenReason.Manual);
            else
                e.ForceShow = true;
        }
    }
}
