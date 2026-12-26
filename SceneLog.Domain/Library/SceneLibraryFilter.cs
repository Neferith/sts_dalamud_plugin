using System.Globalization;
using System.Text;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Library;

/// <summary>Preset de filtre par dates de la bibliothèque.</summary>
public enum LibraryDatePreset
{
    /// <summary>Toutes les dates.</summary>
    All,
    /// <summary>Les 7 derniers jours calendaires, aujourd'hui inclus.</summary>
    Last7Days,
    /// <summary>Les 30 derniers jours calendaires, aujourd'hui inclus.</summary>
    Last30Days,
}

/// <summary>
/// Filtre pur de la bibliothèque : recherche sans accents ni casse dans les titres, lieux,
/// participants et alias, filtre par dates locales et tri antichronologique. Aucune I/O ;
/// <see cref="TimeProvider"/> et <see cref="TimeZoneInfo"/> sont injectés.
/// </summary>
public static class SceneLibraryFilter
{
    /// <summary>Normalise un texte pour la recherche : minuscules, accents retirés.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// Indique si la scène correspond à la requête dans le titre, le lieu, les participants
    /// ou les alias. Une requête vide correspond à toutes les scènes.
    /// </summary>
    public static bool Matches(Scene scene, string? query)
    {
        var normalized = Normalize(query).Trim();
        if (normalized.Length == 0)
            return true;

        if (Normalize(scene.Title).Contains(normalized, StringComparison.Ordinal)
            || Normalize(scene.Place).Contains(normalized, StringComparison.Ordinal))
            return true;

        foreach (var speaker in scene.Speakers)
        {
            if (Normalize(speaker.Name).Contains(normalized, StringComparison.Ordinal)
                || Normalize(speaker.World).Contains(normalized, StringComparison.Ordinal))
                return true;
        }

        foreach (var (key, value) in scene.Aliases)
        {
            if (Normalize(key).Contains(normalized, StringComparison.Ordinal)
                || Normalize(value).Contains(normalized, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>Filtre par requête puis par date locale, aujourd'hui inclus, et trie de la plus récente à la plus ancienne.</summary>
    public static IReadOnlyList<Scene> Apply(
        IReadOnlyList<Scene> scenes,
        string? query,
        LibraryDatePreset preset,
        TimeProvider timeProvider,
        TimeZoneInfo timeZone)
    {
        var threshold = ThresholdDate(preset, timeProvider, timeZone);

        return scenes
            .Where(s => Matches(s, query))
            .Where(s => threshold is null || LocalDate(s.StartedAt, timeZone) >= threshold.Value)
            .OrderByDescending(s => s.StartedAt)
            .ToList();
    }

    /// <summary>Date locale (jour calendaire) du début de la scène, ou null si « Tout ».</summary>
    private static DateTime? ThresholdDate(LibraryDatePreset preset, TimeProvider timeProvider, TimeZoneInfo timeZone)
    {
        var days = preset switch
        {
            LibraryDatePreset.All => 0,
            LibraryDatePreset.Last7Days => 7,
            LibraryDatePreset.Last30Days => 30,
            _ => 0,
        };
        if (days == 0)
            return null;

        var today = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone).Date;
        return today.AddDays(-(days - 1));
    }

    private static DateTime LocalDate(DateTimeOffset at, TimeZoneInfo timeZone)
        => TimeZoneInfo.ConvertTime(at, timeZone).Date;
}
