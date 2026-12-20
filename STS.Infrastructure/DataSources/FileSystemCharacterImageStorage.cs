using Microsoft.Extensions.Configuration;
using Sts.Domain.Character;
using Sts.Domain.Character.DataSources;

namespace Sts.Infrastructure.DataSources;

/// <summary>
/// Implémentation filesystem de <see cref="ICharacterImageStorage"/>.
/// Stocke les portraits dans le dossier configuré (Data:CharacterImagesPath).
/// </summary>
public sealed class FileSystemCharacterImageStorage : ICharacterImageStorage
{
    private readonly string _basePath;

    /// <summary>Initialise le stockage avec le chemin configuré.</summary>
    /// <param name="config">Configuration contenant Data:CharacterImagesPath.</param>
    public FileSystemCharacterImageStorage(IConfiguration config)
    {
        _basePath = config["Data:CharacterImagesPath"]
                    ?? "/data/uploads/characters";
        Directory.CreateDirectory(_basePath);
    }

    /// <inheritdoc/>
    public async Task SaveAsync(Guid characterId, Stream stream, string extension)
    {
        var ext = extension.ToLowerInvariant();
        if (!CharacterImageRules.IsExtensionAllowed(ext))
            throw new ArgumentException($"Extension non supportée : {extension}", nameof(extension));

        // Supprimer l'ancienne image (toute extension) avant d'enregistrer la nouvelle
        foreach (var existing in Directory.GetFiles(_basePath, $"{characterId}.*"))
            File.Delete(existing);

        var filePath = Path.Combine(_basePath, $"{characterId}{ext}");
        await using var fs = File.Create(filePath);
        await stream.CopyToAsync(fs);
    }

    /// <inheritdoc/>
    public Task<CharacterImage?> OpenReadAsync(Guid characterId)
    {
        var files = Directory.GetFiles(_basePath, $"{characterId}.*");
        if (files.Length == 0)
            return Task.FromResult<CharacterImage?>(null);

        var filePath = files[0];
        var contentType = Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream",
        };

        var stream = File.OpenRead(filePath);
        return Task.FromResult<CharacterImage?>(new CharacterImage(stream, contentType));
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid characterId)
    {
        foreach (var file in Directory.GetFiles(_basePath, $"{characterId}.*"))
            File.Delete(file);
        return Task.CompletedTask;
    }
}
