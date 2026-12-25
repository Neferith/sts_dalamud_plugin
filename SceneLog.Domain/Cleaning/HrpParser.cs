namespace SceneLog.Domain.Cleaning;

/// <summary>Marqueur HRP dans un texte : position et sens (ouvrant « (( » ou fermant « )) »).</summary>
public readonly record struct HrpMarker(int Position, bool IsOpen);

/// <summary>Groupe « ( … ) » fermé, avec sa position et son contenu dans le texte d'origine.</summary>
/// <param name="Start">Position de la parenthèse ouvrante.</param>
/// <param name="Length">Longueur du groupe, parenthèses comprises.</param>
/// <param name="Content">Contenu du groupe, sans les parenthèses externes.</param>
public readonly record struct SimpleGroup(int Start, int Length, string Content);

/// <summary>
/// Repère les groupes HRP sans regex et distingue les parenthèses des smileys
/// précédés de « : », « ; », « = » ou « ^ ».
/// </summary>
public static class HrpParser
{
    private const string SmileyPrefixes = ":;=^";

    private static bool IsSmileyPrefix(string text, int position)
        => position > 0 && SmileyPrefixes.Contains(text[position - 1]);

    /// <summary>
    /// Marqueurs doubles « (( » et « )) ». Un « )) » après un smiley ferme une
    /// ouverture du même message si aucune fermeture normale ne la termine plus loin.
    /// </summary>
    public static List<HrpMarker> ParseDouble(string text)
    {
        var markers = new List<HrpMarker>();
        // Le compteur est local à un message : il ne peut pas consommer une ouverture précédente.
        var openDepth = 0;
        var i = 0;
        while (i < text.Length - 1)
        {
            if (text[i] == '(' && text[i + 1] == '(')
            {
                if (!IsSmileyPrefix(text, i))
                {
                    markers.Add(new HrpMarker(i, IsOpen: true));
                    openDepth++;
                }
                i += 2;
            }
            else if (text[i] == ')' && text[i + 1] == ')')
            {
                var smiley = IsSmileyPrefix(text, i);
                var runLength = smiley ? ClosingParenthesisRunLength(text, i) : 0;
                if (smiley && runLength is 2 or 3
                    && openDepth > 0
                    && !HasNormalDoubleCloseBeyond(text, i))
                {
                    // Avec trois « ) », le premier appartient au smiley : la
                    // fermeture double commence au deuxième.
                    var closePosition = runLength == 3 ? i + 1 : i;
                    markers.Add(new HrpMarker(closePosition, IsOpen: false));
                    openDepth--;
                    i += runLength;
                }
                else
                {
                    if (!smiley)
                    {
                        markers.Add(new HrpMarker(i, IsOpen: false));
                        if (openDepth > 0)
                            openDepth--;
                    }
                    i += 2;
                }
            }
            else
            {
                i++;
            }
        }
        return markers;
    }

    private static int ClosingParenthesisRunLength(string text, int position)
    {
        var end = position;
        while (end < text.Length && text[end] == ')')
            end++;
        return end - position;
    }

    private static bool HasNormalDoubleCloseBeyond(string text, int position)
    {
        var depth = 1;
        for (var i = position + 2; i < text.Length - 1; i++)
        {
            if (text[i] == '(' && text[i + 1] == '(')
            {
                if (!IsSmileyPrefix(text, i))
                    depth++;
                i++;
            }
            else if (text[i] == ')' && text[i + 1] == ')')
            {
                if (IsSmileyPrefix(text, i))
                    continue;

                depth--;
                if (depth == 0)
                    return true;
                i++;
            }
        }
        return false;
    }

    /// <summary>
    /// Retourne les groupes simples fermés les plus externes. Un groupe fermé dans une
    /// ouverture jamais refermée est conservé ; les groupes imbriqués dans un groupe
    /// fermé sont déjà couverts par ce dernier.
    /// </summary>
    public static List<SimpleGroup> ClosedSimpleGroups(string text)
    {
        var open = new List<int>();
        var closed = new List<SimpleGroup>();

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '(')
            {
                if (!IsSmileyPrefix(text, i))
                    open.Add(i);
                continue;
            }
            if (c != ')')
                continue;

            if (IsSmileyPrefix(text, i)
                && (open.Count != 1 || HasNormalCloseBeyond(text, i)))
                continue;
            if (open.Count == 0)
                continue;

            var start = open[^1];
            open.RemoveAt(open.Count - 1);
            var length = i - start + 1;
            closed.Add(new SimpleGroup(
                start,
                length,
                text.Substring(start + 1, length - 2).Trim()));
        }

        closed.Sort(static (a, b) =>
        {
            var byStart = a.Start.CompareTo(b.Start);
            return byStart != 0 ? byStart : b.Length.CompareTo(a.Length);
        });

        var groups = new List<SimpleGroup>();
        var coveredEnd = -1;
        foreach (var group in closed)
        {
            var end = group.Start + group.Length;
            if (end <= coveredEnd)
                continue;
            groups.Add(group);
            coveredEnd = end;
        }
        return groups;
    }

    // Un smiley ne ferme le groupe de profondeur 1 que si aucune parenthèse normale
    // ne le fermera plus loin. Les ouvertures imbriquées sont suivies pour ne pas
    // confondre la fermeture d'un groupe interne avec celle du groupe courant.
    private static bool HasNormalCloseBeyond(string text, int position)
    {
        var depth = 1;
        for (var i = position + 1; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '(' && c != ')')
                continue;
            if (IsSmileyPrefix(text, i))
                continue;

            depth += c == '(' ? 1 : -1;
            if (depth == 0)
                return true;
        }
        return false;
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
