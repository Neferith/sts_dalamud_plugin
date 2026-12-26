using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Applique les choix manuels « Hide » et « Show » avant le nettoyage automatique.</summary>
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
