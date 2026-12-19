namespace Sts.Domain.Character.DataSources;

/// <summary>Image de personnage avec son type de contenu.</summary>
/// <param name="Content">Flux binaire de l'image.</param>
/// <param name="ContentType">Type MIME (image/jpeg, image/png, image/webp).</param>
public record CharacterImage(Stream Content, string ContentType);

/// <summary>
/// Contrat d'accès au stockage des portraits de personnages.
/// Implémentations : filesystem (Infrastructure), mémoire (tests).
/// </summary>
public interface ICharacterImageStorage
{
    /// <summary>Extensions de fichiers image autorisées pour les portraits.</summary>
    static readonly HashSet<string> AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>
    /// Enregistre une image pour un personnage, en remplaçant l'existante.
    /// L'ancien fichier (toute extension) est supprimé.
    /// </summary>
    /// <param name="characterId">Identifiant du personnage.</param>
    /// <param name="stream">Flux binaire de l'image.</param>
    /// <param name="extension">Extension validée (ex: ".png").</param>
    Task SaveAsync(Guid characterId, Stream stream, string extension);

    /// <summary>Ouvre l'image d'un personnage en lecture, ou null si absente.</summary>
    /// <param name="characterId">Identifiant du personnage.</param>
    Task<CharacterImage?> OpenReadAsync(Guid characterId);

    /// <summary>Supprime l'image d'un personnage, si elle existe.</summary>
    /// <param name="characterId">Identifiant du personnage.</param>
    Task DeleteAsync(Guid characterId);
}
