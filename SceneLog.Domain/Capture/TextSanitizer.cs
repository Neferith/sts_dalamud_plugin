using System.Text;

namespace SceneLog.Domain.Capture;

/// <summary>
/// Nettoie le texte brut capturé : retire les caractères privés du jeu
/// (U+E000–U+F8FF), convertit \r, \n et \t en espace, supprime les autres
/// caractères de contrôle, réduit les espaces multiples et supprime les espaces
/// en début et fin. Accents, guillemets, tirets et apostrophes sont conservés tels quels.
/// </summary>
public static class TextSanitizer
{
    /// <summary>Nettoie un texte brut. Retourne une chaîne vide si le texte est null ou vide après nettoyage.</summary>
    /// <param name="text">Texte brut à nettoyer.</param>
    /// <returns>Le texte nettoyé.</returns>
    public static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c >= '\uE000' && c <= '\uF8FF')
                continue; // Caractères privés du jeu.
            if (c is '\r' or '\n' or '\t')
            {
                sb.Append(' '); // Sauts de ligne et tabulations devient une espace.
                continue;
            }
            if (char.IsControl(c))
                continue; // Autres caractères de contrôle.
            sb.Append(c);
        }

        // Réduit les espaces multiples puis supprime ceux en début et fin.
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
