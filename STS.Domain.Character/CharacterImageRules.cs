namespace Sts.Domain.Character;

/// <summary>
/// Règles métier partagées pour les portraits de personnages :
/// formats de fichiers acceptés et taille maximale.
/// Utilisées par le use case d'upload, l'API et le plugin.
/// </summary>
public static class CharacterImageRules
{
    private static readonly HashSet<string> _allowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>Extensions de fichiers image acceptées (minuscules, avec point). Lecture seule.</summary>
    public static IReadOnlySet<string> AllowedExtensions => _allowedExtensions;

    /// <summary>Taille maximale d'un portrait en octets (5 Mo).</summary>
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;

    /// <summary>Vérifie si une extension est acceptée.</summary>
    public static bool IsExtensionAllowed(string extension)
        => _allowedExtensions.Contains(extension.ToLowerInvariant());

    /// <summary>Vérifie si une taille de fichier est acceptée.</summary>
    public static bool IsSizeAllowed(long sizeBytes)
        => sizeBytes <= MaxFileSizeBytes;
}
