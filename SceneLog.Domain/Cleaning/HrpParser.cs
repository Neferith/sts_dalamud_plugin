namespace SceneLog.Domain.Cleaning;

/// <summary>Marqueur HRP dans un texte : position et sens (ouvrant « (( » ou fermant « )) »).</summary>
public readonly record struct HrpMarker(int Position, bool IsOpen);

/// <summary>
/// Repère les marqueurs HRP dans un texte, sans regex (pas de retour arrière).
/// « (( » et « )) » immédiatement précédés de « : », « ; », « = » ou « ^ » sont ignorés (smileys).
/// </summary>
public static class HrpParser
{
    private const string SmileyPrefixes = ":;=^";

    private static bool IsSmileyPrefix(string text, int position)
        => position > 0 && SmileyPrefixes.Contains(text[position - 1]);

    /// <summary>Marqueurs doubles « (( » et « )) ».</summary>
    public static List<HrpMarker> ParseDouble(string text)
    {
        var markers = new List<HrpMarker>();
        var i = 0;
        while (i < text.Length - 1)
        {
            if (text[i] == '(' && text[i + 1] == '(')
            {
                if (!IsSmileyPrefix(text, i))
                    markers.Add(new HrpMarker(i, IsOpen: true));
                i += 2;
            }
            else if (text[i] == ')' && text[i + 1] == ')')
            {
                if (!IsSmileyPrefix(text, i))
                    markers.Add(new HrpMarker(i, IsOpen: false));
                i += 2;
            }
            else
            {
                i++;
            }
        }
        return markers;
    }

    /// <summary>
    /// Détecte un message entièrement entouré d'UN groupe « ( … ) » : le texte (après
    /// suppression des espaces aux bords) commence par « ( » et la première parenthèse
    /// ouvrante se referme sur le tout dernier caractère. Retourne le contenu interne
    /// (sans les parenthèses, espaces des bords retirés), ou null sinon.
    /// Chaque parenthèse compte (y compris celles des doubles « (( »/» )) ») ; un « ( »
    /// ou « ) » précédé de « : », « ; », « = » ou « ^ » est un smiley et ne compte pas,
    /// SAUF s'il termine le message alors qu'un seul groupe reste ouvert : il le ferme.
    /// Scan linéaire, sans regex.
    /// </summary>
    public static string? EnclosedSimpleGroupContent(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length < 2 || trimmed[0] != '(')
            return null;

        var depth = 0;
        for (var i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (c != '(' && c != ')')
                continue;

            if (IsSmileyPrefix(trimmed, i))
            {
                // Un smiley ne compte pas, sauf s'il termine le message alors qu'un seul
                // groupe reste ouvert : il le ferme.
                if (c != ')' || i != trimmed.Length - 1 || depth != 1)
                    continue;
            }

            depth += c == '(' ? 1 : -1;
            if (depth < 0)
                return null;

            if (depth == 0)
            {
                // La première ouvrante se referme ici : le groupe n'englobe le message
                // que si c'est le tout dernier caractère.
                if (i != trimmed.Length - 1)
                    return null;

                return trimmed.Substring(1, trimmed.Length - 2).Trim();
            }
        }

        return null; // Jamais refermé.
    }

    /// <summary>
    /// Profondeur des parenthèses restées ouvertes avant la position donnée : chaque
    /// « ( » compte +1, chaque « ) » -1, smileys ignorés. Sert à savoir si un « )) »
    /// ferme des « ( » simples du même message (profondeur &gt; 0).
    /// </summary>
    public static int UnclosedParenDepthBefore(string text, int position)
    {
        var depth = 0;
        for (var i = 0; i < position && i < text.Length; i++)
        {
            var c = text[i];
            if (c != '(' && c != ')')
                continue;
            if (IsSmileyPrefix(text, i))
                continue;
            depth += c == '(' ? 1 : -1;
        }
        return depth;
    }
}
