namespace SceneLog.Domain.Export;

/// <summary>
/// Attribue les couleurs selon l'ordre d'apparition des noms affichés, jamais via
/// GetHashCode. Partage ce calcul entre le HTML et son aperçu.
/// </summary>
public static class ExportNameColors
{
    /// <summary>
    /// Assigne un index à chaque nom selon sa première apparition dans les lignes.
    /// Les consommateurs appliquent le cycle de la palette.
    /// </summary>
    public static Dictionary<string, int> ByAppearance(IEnumerable<PreparedLine> lines)
    {
        var colorIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (line.DisplayName is not null && !colorIndex.ContainsKey(line.DisplayName))
                colorIndex[line.DisplayName] = colorIndex.Count;
        }
        return colorIndex;
    }
}
