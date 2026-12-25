namespace SceneLog.Domain.Models;

/// <summary>
/// Calcule les participants d'une scène à partir de ses entrées. Fonction partagée
/// par l'enregistreur, le stockage et les use cases.
/// </summary>
public static class SceneSpeakers
{
    /// <summary>
    /// Recalcule les participants par <see cref="Speaker.Key"/>, dans l'ordre de première
    /// apparition. Ignore les entrées sans locuteur.
    /// </summary>
    public static List<Speaker> FromEntries(IReadOnlyList<SceneEntry> entries)
        => entries
            .Where(e => e.Speaker is not null)
            .Select(e => e.Speaker!)
            .GroupBy(s => s.Key)
            .Select(g => g.First())
            .ToList();
}
