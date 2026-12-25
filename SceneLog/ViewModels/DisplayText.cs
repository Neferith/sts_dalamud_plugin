using System;

namespace SceneLog.ViewModels;

/// <summary>Fonctions communes de composition et de coupe des textes affichés.</summary>
public static class DisplayText
{
    /// <summary>
    /// Compteur avec le mot accordé : « 0 ligne », « 1 ligne », « 2 lignes »,
    /// « 1 message », « 24 messages ». Singulier pour 0 et 1 (règle française),
    /// pluriel au-delà.
    /// </summary>
    public static string CountLabel(int count, string singular, string plural)
        => $"{count} {(count <= 1 ? singular : plural)}";

    /// <summary>
    /// Coupe un texte long avec « … » pour tenir dans une largeur donnée.
    /// <paramref name="measure"/> mesure la largeur rendue d'un texte.
    /// Ne coupe jamais une paire de substitution (emoji) en deux.
    /// </summary>
    public static string FitText(string text, float width, Func<string, float> measure)
    {
        if (measure(text) <= width)
            return text;

        const string ellipsis = "…";
        var lo = 0;
        var hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (measure(text[..mid] + ellipsis) <= width)
                lo = mid;
            else
                hi = mid - 1;
        }
        // La coupe tomberait entre les deux moitiés d'une paire de substitution.
        if (lo > 0 && char.IsHighSurrogate(text[lo - 1]))
            lo--;
        return text[..lo] + ellipsis;
    }
}
