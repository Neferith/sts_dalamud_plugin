using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.Tests.Character.Fakes;
using Xunit;

namespace Sts.Domain.Tests.Character.UseCases;

public sealed class UploadCharacterImageUseCaseTests
{
    private static Sts.Domain.Character.Character MakeCharacter(Guid? userId = null)
        => new() { Id = Guid.NewGuid(), Name = "Test", UserId = userId };

    [Fact]
    public async Task ExecuteAsync_CharacterNotFound_ReturnsError()
    {
        var repo = new FakeCharacterRepository();
        var storage = new FakeCharacterImageStorage();
        var uc = new UploadCharacterImageUseCase(repo, storage);

        using var stream = new MemoryStream([1, 2, 3]);
        var result = await uc.ExecuteAsync(Guid.NewGuid(), stream, "test.png");

        result.ImageUrl.Should().BeNull();
        result.Error.Should().Be("Personnage introuvable.");
        storage.SavedImages.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_InvalidExtension_ReturnsError()
    {
        var repo = new FakeCharacterRepository();
        var character = MakeCharacter();
        repo.Characters.Add(character);
        var storage = new FakeCharacterImageStorage();
        var uc = new UploadCharacterImageUseCase(repo, storage);

        using var stream = new MemoryStream([1, 2, 3]);
        var result = await uc.ExecuteAsync(character.Id, stream, "test.gif");

        result.ImageUrl.Should().BeNull();
        result.Error.Should().Be("Format non supporté. Utilisez JPG, PNG ou WebP.");
        storage.SavedImages.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ValidPng_SavesImageAndUpdatesUrl()
    {
        var repo = new FakeCharacterRepository();
        var character = MakeCharacter();
        repo.Characters.Add(character);
        var storage = new FakeCharacterImageStorage();
        var uc = new UploadCharacterImageUseCase(repo, storage);

        using var stream = new MemoryStream([1, 2, 3]);
        var result = await uc.ExecuteAsync(character.Id, stream, "portrait.png");

        result.Error.Should().BeNull();
        result.ImageUrl.Should().Be($"/api/characters/{character.Id}/image");
        storage.SavedImages.Should().ContainKey(character.Id);
        storage.LastSavedExtension.Should().Be(".png");
        character.ImageUrl.Should().Be($"/api/characters/{character.Id}/image");
        repo.SavedCharacter.Should().NotBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_ValidJpg_SavesWithJpgExtension()
    {
        var repo = new FakeCharacterRepository();
        var character = MakeCharacter();
        repo.Characters.Add(character);
        var storage = new FakeCharacterImageStorage();
        var uc = new UploadCharacterImageUseCase(repo, storage);

        using var stream = new MemoryStream([1, 2, 3]);
        var result = await uc.ExecuteAsync(character.Id, stream, "photo.JPG");

        result.Error.Should().BeNull();
        storage.LastSavedExtension.Should().Be(".jpg");
    }

    [Fact]
    public async Task ExecuteAsync_ReplacesExistingImage()
    {
        var repo = new FakeCharacterRepository();
        var character = MakeCharacter();
        repo.Characters.Add(character);
        var storage = new FakeCharacterImageStorage();
        var uc = new UploadCharacterImageUseCase(repo, storage);

        // Premier upload : PNG
        using var stream1 = new MemoryStream([1, 2, 3]);
        await uc.ExecuteAsync(character.Id, stream1, "first.png");

        // Deuxième upload : JPG (doit remplacer)
        using var stream2 = new MemoryStream([4, 5, 6]);
        var result = await uc.ExecuteAsync(character.Id, stream2, "second.jpg");

        result.Error.Should().BeNull();
        storage.SavedImages.Should().ContainKey(character.Id);
        storage.LastSavedExtension.Should().Be(".jpg");
        storage.SavedImages[character.Id].Extension.Should().Be(".jpg");
    }
}
