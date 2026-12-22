using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Étape 4 — jets : masque les jets si l'option « garder les jets » est désactivée.</summary>
public sealed class RollsStep : ICleaningStep
{
    /// <inheritdoc/>
    public void Apply(Scene scene, List<CleaningEntry> entries)
    {
        if (scene.Cleaning.KeepRolls)
            return;

        foreach (var e in entries)
        {
            if (e.IsHidden || e.ForceShow)
                continue;

            if (e.IsRoll)
                e.Hide(HiddenReason.RollsDisabled);
        }
    }
}
