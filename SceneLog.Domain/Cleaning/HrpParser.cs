namespace SceneLog.Domain.Cleaning;

/// <summary>Marqueur HRP dans un texte : position et sens (ouvrant « (( » ou fermant « )) »).</summary>
public readonly record struct HrpMarker(int Position, bool IsOpen);

/// <summary>
/// Repère les marqueurs HRP sans regex. Ignore les smileys dont les parenthèses
/// sont précédées de « : », « ; », « = » ou « ^ ».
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
    /// Retourne le contenu si le texte est entièrement entouré d'un groupe « ( … ) »,
    /// null sinon. Chaque parenthèse compte, sauf les smileys précédés de « : », « ; »,
    /// « = » ou « ^ » ; un smiley final ferme toutefois un dernier groupe ouvert.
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
                if (c != ')' || i != trimmed.Length - 1 || depth != 1)
                    continue;
            }

            depth += c == '(' ? 1 : -1;
            if (depth < 0)
                return null;

            if (depth == 0)
            {
                if (i != trimmed.Length - 1)
                    return null;

                return trimmed.Substring(1, trimmed.Length - 2).Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// Profondeur des parenthèses ouvertes avant la position, smileys ignorés.
    /// Sert à distinguer un « )) » qui ferme des parenthèses simples du même message.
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
