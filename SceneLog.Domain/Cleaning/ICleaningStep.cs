using SceneLog.Domain.Models;

namespace SceneLog.Domain.Cleaning;

/// <summary>Une étape du pipeline de nettoyage, testable seule.</summary>
public interface ICleaningStep
{
    /// <summary>Applique l'étape sans modifier la scène ni les entrées d'origine.</summary>
    /// <param name="scene">Scène (réglages), en lecture seule.</param>
    /// <param name="entries">Entrées de travail, dans l'ordre des Id.</param>
    void Apply(Scene scene, List<CleaningEntry> entries);
}
