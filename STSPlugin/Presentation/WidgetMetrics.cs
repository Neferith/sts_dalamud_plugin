using System.Numerics;

namespace STSPlugin.Presentation;

/// <summary>Calcule les mesures communes des widgets sans dépendre d'ImGui.</summary>
public static class WidgetMetrics
{
    /// <summary>Met à l'échelle une mesure.</summary>
    /// <param name="value">Mesure avant mise à l'échelle.</param>
    /// <param name="scale">Facteur d'échelle.</param>
    /// <returns>La mesure mise à l'échelle.</returns>
    public static float Scale(float value, float scale)
        => value * scale;

    /// <summary>Met à l'échelle un couple de dimensions.</summary>
    /// <param name="value">Dimensions avant mise à l'échelle.</param>
    /// <param name="scale">Facteur d'échelle.</param>
    /// <returns>Les dimensions mises à l'échelle.</returns>
    public static Vector2 Scale(Vector2 value, float scale)
        => value * scale;

    /// <summary>Calcule le décalage qui centre un contenu dans son conteneur.</summary>
    /// <param name="containerSize">Dimensions du conteneur.</param>
    /// <param name="contentSize">Dimensions du contenu.</param>
    /// <returns>Le décalage du coin supérieur gauche du contenu.</returns>
    public static Vector2 CenteredOffset(Vector2 containerSize, Vector2 contentSize)
        => (containerSize - contentSize) / 2f;
}
