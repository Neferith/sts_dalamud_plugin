using System.Numerics;

namespace STSPlugin.Presentation;

/// <summary>Convertit les couleurs RGB du thème sans dépendre d'ImGui.</summary>
public static class HexColorConverter
{
    /// <summary>Convertit une couleur 0xRRGGBB en composantes flottantes opaques.</summary>
    /// <param name="rgb">Couleur RGB.</param>
    /// <returns>Les composantes rouge, verte, bleue et alpha.</returns>
    public static Vector4 FromRgb(uint rgb)
        => new(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            1f);
}
