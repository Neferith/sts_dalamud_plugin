using System.Text;

namespace SceneLog.Domain.Capture;

/// <summary>
/// Nettoie le texte capturé en retirant les caractères privés et de contrôle du jeu.
/// Convertit les sauts de ligne et tabulations en espaces, puis réduit et rogne les espaces.
/// </summary>
public static class TextSanitizer
{
    /// <summary>Nettoie un texte brut, ou retourne une chaîne vide si le résultat est vide.</summary>
    /// <param name="text">Texte brut à nettoyer.</param>
    public static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c >= '\uE000' && c <= '\uF8FF')
                continue;
            if (c is '\r' or '\n' or '\t')
            {
                sb.Append(' ');
                continue;
            }
            if (char.IsControl(c))
                continue;
            sb.Append(c);
        }

        var cleaned = sb.ToString();
        var collapsed = new StringBuilder(cleaned.Length);
        var previousWasSpace = false;
        foreach (var c in cleaned)
        {
            if (c == ' ')
            {
                if (previousWasSpace)
                    continue;
                previousWasSpace = true;
            }
            else
            {
                previousWasSpace = false;
            }
            collapsed.Append(c);
        }

        return collapsed.ToString().Trim(' ');
    }
}
