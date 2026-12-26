using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace STSPlugin.Presentation;

/// <summary>Recherche dans des textes, sans tenir compte de la casse ni des accents.</summary>
public static class TextSearch
{
    /// <summary>Indique si un des textes contient la recherche.</summary>
    /// <param name="query">Recherche saisie. Vide, elle accepte tout.</param>
    /// <param name="texts">Textes examinés.</param>
    /// <returns>Vrai si la recherche est trouvée.</returns>
    public static bool Matches(string query, params string?[] texts)
    {
        var normalizedQuery = Normalize(query.Trim());
        return normalizedQuery.Length == 0
            || texts.Any(text => text is not null && Normalize(text).Contains(normalizedQuery, StringComparison.Ordinal));
    }

    private static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(character));
        }

        // La décomposition Unicode laisse les ligatures et l'apostrophe typographique.
        return result.Replace("œ", "oe").Replace("æ", "ae").Replace('’', '\'').ToString();
    }
}
