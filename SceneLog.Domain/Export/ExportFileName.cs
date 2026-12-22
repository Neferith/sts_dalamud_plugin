using System.Globalization;
using System.Text;

namespace SceneLog.Domain.Export;

/// <summary>
/// Nom de fichier d'export (lot 7.1) : « 2026-12-21 - Titre.md ». Retire les
/// caractères interdits par Windows, les points et espaces finaux ; gère les noms
/// réservés (CON, NUL…), le titre vide et 80 caractères maximum pour le titre.
/// </summary>
public static class ExportFileName
{
    /// <summary>Longueur maximale du titre dans le nom de fichier.</summary>
    public const int MaxTitleLength = 80;

    private static readonly char[] Forbidden = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Construit le nom de fichier complet, extension sans le point (« md »).</summary>
    public static string Build(DateTimeOffset startedAt, TimeZoneInfo timeZone, string title, string extension)
    {
        var local = TimeZoneInfo.ConvertTime(startedAt, timeZone);
        var date = local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return $"{date} - {SanitizeTitle(title)}.{extension}";
    }

    /// <summary>
    /// Assainit un titre pour un nom de fichier Windows : caractères interdits retirés,
    /// points et espaces finaux retirés, 80 caractères maximum, titre vide remplacé,
    /// nom réservé suffixé d'un « _ ».
    /// </summary>
    public static string SanitizeTitle(string title)
    {
        var sb = new StringBuilder(title.Length);
        foreach (var c in title)
        {
            if (c < 32 || Forbidden.Contains(c))
                continue;
            sb.Append(c);
        }

        var sanitized = sb.ToString().TrimStart(' ').TrimEnd(' ', '.');
        if (sanitized.Length > MaxTitleLength)
        {
            sanitized = sanitized[..MaxTitleLength];
            // Ne pas couper un emoji (paire de substitution) en deux à la troncature.
            if (sanitized.Length > 0 && char.IsHighSurrogate(sanitized[^1]))
                sanitized = sanitized[..^1];
            sanitized = sanitized.TrimEnd(' ', '.');
        }
        if (string.IsNullOrWhiteSpace(sanitized))
            sanitized = "Scène";
        if (Reserved.Contains(sanitized))
            sanitized += "_";
        return sanitized;
    }
}
