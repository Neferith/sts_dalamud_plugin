namespace SceneLog.Domain.Export;

/// <summary>
/// Palette sombre partagée par le CSS de <see cref="HtmlExporter"/> et l'aperçu HTML.
/// Les huit couleurs garantissent un contraste d'au moins 4,5 sur #131315.
/// </summary>
public static class ExportNamePalette
{
    /// <summary>Huit couleurs sombres en RGB (0xRRGGBB), index 0 à 7.</summary>
    public static readonly IReadOnlyList<uint> DarkRgb = new uint[]
    {
        0x79b8ff, 0xd2a8ff, 0x7ee2b8, 0xf2cc60,
        0xff7b72, 0x56d364, 0xff9bce, 0xffa657,
    };
}
