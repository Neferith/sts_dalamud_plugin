namespace SceneLog.Domain.Export;

/// <summary>
/// Attribution des couleurs des noms selon l'ORDRE D'APPARITION des noms affichés
/// (jamais GetHashCode) — extraite d'HtmlExporter (lot 8.5) et partagée avec
/// l'aperçu HTML mis en forme. Le HTML généré ne change pas.
/// </summary>
public static class ExportNameColors
{
    /// <summary>
    /// Assigne à chaque nom affiché un index selon son ordre d'apparition dans
    /// les lignes (seuls les lignes avec un nom séparé comptent). L'index brut
    /// est réduit modulo 8 par les consommateurs (cycle de la palette).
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
