namespace SceneLog.Domain.Models;

/// <summary>
/// Calcul des participants d'une scène à partir de ses entrées. Fonction unique
/// du domain, partagée par l'enregistreur, le stockage et les use cases.
/// </summary>
public static class SceneSpeakers
{
    /// <summary>
    /// Recalcule la liste des participants : une entrée par clé (<see cref="Speaker.Key"/>),
    /// dans l'ordre de première apparition. Les entrées sans locuteur sont ignorées.
    /// </summary>
    /// <param name="entries">Entrées de la scène.</param>
    /// <returns>Les participants, sans doublon de clé.</returns>
    public static List<Speaker> FromEntries(IReadOnlyList<SceneEntry> entries)
        => entries
            .Where(e => e.Speaker is not null)
            .Select(e => e.Speaker!)
            .GroupBy(s => s.Key)
            .Select(g => g.First())
            .ToList();
}
