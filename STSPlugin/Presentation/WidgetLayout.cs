using System;
using System.Collections.Generic;
using System.Numerics;

namespace STSPlugin.Presentation;

/// <summary>Calcule les largeurs et les ratios des widgets sans les dessiner.</summary>
public static class WidgetLayout
{
    /// <summary>Calcule la largeur commune des boutons d'un choix segmenté.</summary>
    /// <param name="availableWidth">Largeur disponible.</param>
    /// <param name="count">Nombre de boutons.</param>
    /// <param name="spacing">Espacement entre les boutons.</param>
    /// <returns>La largeur de chaque bouton, sans valeur négative.</returns>
    public static float SegmentedButtonWidth(float availableWidth, int count, float spacing)
    {
        if (availableWidth < 0f)
            throw new ArgumentOutOfRangeException(nameof(availableWidth));
        if (count <= 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (spacing < 0f)
            throw new ArgumentOutOfRangeException(nameof(spacing));

        return Math.Max(0f, (availableWidth - spacing * (count - 1)) / count);
    }

    /// <summary>Indique si un élément tient à la suite des précédents sur sa ligne.</summary>
    /// <param name="usedWidth">Largeur déjà occupée sur la ligne.</param>
    /// <param name="itemWidth">Largeur de l'élément.</param>
    /// <param name="spacing">Espacement avant l'élément.</param>
    /// <param name="availableWidth">Largeur de la ligne.</param>
    /// <returns>Vrai si l'élément reste sur la ligne.</returns>
    public static bool FitsOnLine(float usedWidth, float itemWidth, float spacing, float availableWidth)
        => usedWidth + spacing + itemWidth <= availableWidth;

    /// <summary>Calcule la largeur d'une case ou d'un radio avec son libellé.</summary>
    /// <param name="boxSize">Largeur de la case.</param>
    /// <param name="textWidth">Largeur du libellé.</param>
    /// <param name="spacing">Espacement entre la case et le libellé.</param>
    /// <returns>La largeur totale du choix.</returns>
    public static float ChoiceWidth(float boxSize, float textWidth, float spacing)
        => boxSize + spacing + textWidth;

    /// <summary>Calcule la largeur texte en réservant les boutons d'une ligne.</summary>
    /// <param name="availableWidth">Largeur disponible pour toute la ligne.</param>
    /// <param name="buttonsWidth">Largeur réservée aux boutons.</param>
    /// <param name="spacing">Espacement entre le texte et les boutons.</param>
    /// <returns>La largeur texte, sans valeur négative.</returns>
    public static float ItemTextWidth(float availableWidth, float buttonsWidth, float spacing)
        => Math.Max(0f, availableWidth - buttonsWidth - spacing);

    /// <summary>Mesure une série de libellés avec un complément et des espacements.</summary>
    /// <param name="labels">Libellés à mesurer.</param>
    /// <param name="measure">Fonction qui mesure un libellé.</param>
    /// <param name="additionPerLabel">Largeur supplémentaire pour chaque libellé, par exemple le padding d'un bouton.</param>
    /// <param name="spacing">Espacement entre deux libellés.</param>
    /// <returns>La largeur totale de la série.</returns>
    public static float MeasureLabelsWidth(
        IReadOnlyList<string> labels,
        Func<string, float> measure,
        float additionPerLabel,
        float spacing)
    {
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(measure);

        var width = 0f;
        for (var i = 0; i < labels.Count; i++)
        {
            if (i > 0)
                width += spacing;
            width += measure(labels[i]) + additionPerLabel;
        }

        return width;
    }

    /// <summary>Ajuste un portrait dans une boîte en préservant son ratio, sans agrandissement.</summary>
    /// <param name="sourceWidth">Largeur source.</param>
    /// <param name="sourceHeight">Hauteur source.</param>
    /// <param name="maxWidth">Largeur maximale.</param>
    /// <param name="maxHeight">Hauteur maximale.</param>
    /// <returns>Les dimensions ajustées.</returns>
    public static Vector2 FitPortrait(float sourceWidth, float sourceHeight, float maxWidth, float maxHeight)
    {
        if (sourceWidth <= 0f)
            throw new ArgumentOutOfRangeException(nameof(sourceWidth));
        if (sourceHeight <= 0f)
            throw new ArgumentOutOfRangeException(nameof(sourceHeight));
        if (maxWidth <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maxWidth));
        if (maxHeight <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maxHeight));

        var scale = Math.Min(1f, Math.Min(maxWidth / sourceWidth, maxHeight / sourceHeight));
        return new Vector2(sourceWidth * scale, sourceHeight * scale);
    }
}
