using System;

namespace SceneLog.ViewModels;

/// <summary>Fonctions communes de composition et de coupe des textes affichés.</summary>
public static class DisplayText
{
    /// <summary>Compteur avec accord français : singulier pour 0 et 1, pluriel au-delà.</summary>
    public static string CountLabel(int count, string singular, string plural)
        => $"{count} {(count <= 1 ? singular : plural)}";

    /// <summary>Coupe un texte avec « … » selon la largeur mesurée, sans casser une paire de substitution.</summary>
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
        if (lo > 0 && char.IsHighSurrogate(text[lo - 1]))
            lo--;
        return text[..lo] + ellipsis;
    }
}
