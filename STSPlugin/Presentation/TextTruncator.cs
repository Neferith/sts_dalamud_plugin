using System;
using System.Globalization;
using System.Text;

namespace STSPlugin.Presentation;

/// <summary>Tronque un texte selon une largeur mesurée par la vue.</summary>
public static class TextTruncator
{
    /// <summary>Tronque un texte avec une ellipse sans couper un élément Unicode.</summary>
    /// <param name="text">Texte complet à conserver par l'appelant pour une infobulle.</param>
    /// <param name="maxWidth">Largeur maximale.</param>
    /// <param name="measure">Fonction qui mesure un texte.</param>
    /// <returns>Le texte original ou sa forme tronquée.</returns>
    public static string Truncate(string text, float maxWidth, Func<string, float> measure)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(measure);
        if (maxWidth < 0f)
            throw new ArgumentOutOfRangeException(nameof(maxWidth));

        if (text.Length == 0 || measure(text) <= maxWidth)
            return text;

        const string ellipsis = "…";
        if (measure(ellipsis) > maxWidth)
            return string.Empty;

        var result = new StringBuilder();
        var best = ellipsis;
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            var element = enumerator.GetTextElement();
            var candidate = result.ToString() + element + ellipsis;
            if (measure(candidate) > maxWidth)
                break;

            result.Append(element);
            best = result.ToString() + ellipsis;
        }

        return best;
    }
}
