namespace SceneLog.Domain.Export;

/// <summary>
/// Palette SOMBRE des couleurs de noms, définie UNE SEULE FOIS (lot 8.5) : le CSS
/// de <see cref="HtmlExporter"/> et l'aperçu HTML mis en forme de la fenêtre
/// d'export utilisent ces mêmes valeurs. --n6 vaut 0xff9bce (avant : identique
/// à --n1, 0xd2a8ff). Contraste ≥ 4,5 sur #131315 pour les huit (testé).
/// </summary>
public static class ExportNamePalette
{
    /// <summary>Les 8 couleurs sombres en RGB (0xRRGGBB), index 0 à 7.</summary>
    public static readonly IReadOnlyList<uint> DarkRgb = new uint[]
    {
        0x79b8ff, 0xd2a8ff, 0x7ee2b8, 0xf2cc60,
        0xff7b72, 0x56d364, 0xff9bce, 0xffa657,
    };
}
