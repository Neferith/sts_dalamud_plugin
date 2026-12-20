using Sts.Domain.Character.DataSources;

namespace Sts.Domain.Tests.Character.Fakes;

/// <summary>
/// Implémentation contrôlée de <see cref="ICharacterImageStorage"/> pour tester les use cases.
/// </summary>
internal sealed class FakeCharacterImageStorage : ICharacterImageStorage
{
    public Dictionary<Guid, (byte[] Data, string Extension)> SavedImages { get; } = [];
    public List<Guid> DeletedIds { get; } = [];
    public Guid? LastSavedId { get; private set; }
    public string? LastSavedExtension { get; private set; }

    public Task SaveAsync(Guid characterId, Stream stream, string extension)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        SavedImages[characterId] = (ms.ToArray(), extension);
        LastSavedId = characterId;
        LastSavedExtension = extension;
        return Task.CompletedTask;
    }

    public Task<CharacterImage?> OpenReadAsync(Guid characterId)
    {
        if (!SavedImages.TryGetValue(characterId, out var entry))
            return Task.FromResult<CharacterImage?>(null);

        var contentType = entry.Extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream",
        };

        var stream = new MemoryStream(entry.Data);
        return Task.FromResult<CharacterImage?>(new CharacterImage(stream, contentType));
    }

    public Task DeleteAsync(Guid characterId)
    {
        SavedImages.Remove(characterId);
        DeletedIds.Add(characterId);
        return Task.CompletedTask;
    }
}
