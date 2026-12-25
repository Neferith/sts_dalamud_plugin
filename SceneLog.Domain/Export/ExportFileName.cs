using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SceneLog.Domain.Export;

/// <summary>
/// Construit un nom de fichier Windows sûr, avec date et titre de 80 caractères maximum.
/// Retire les caractères interdits et gère les noms réservés et les titres vides.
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
    /// Garantit l'extension sur un chemin du dialogue Dalamud, qui ne l'ajoute pas avec
    /// les filtres à accolades. L'ajoute en fin de chemin sans tenir compte de la casse
    /// ni se fier au dernier point ; le paramètre accepte un point initial optionnel.
    /// </summary>
    public static string EnsureExtension(string path, string extension)
    {
        var ext = extension.StartsWith('.') ? extension : "." + extension;
        return path.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? path : path + ext;
    }

    /// <summary>
    /// Assainit un titre pour Windows : caractères interdits et espaces superflus retirés,
    /// 80 caractères maximum. Gère les titres vides et noms réservés, sans couper les emoji.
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

        var sanitized = Regex.Replace(sb.ToString(), " {2,}", " ");
        sanitized = sanitized.TrimStart(' ').TrimEnd(' ', '.');
        if (sanitized.Length > MaxTitleLength)
        {
            sanitized = sanitized[..MaxTitleLength];
            // Ne pas couper une paire de substitution.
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
