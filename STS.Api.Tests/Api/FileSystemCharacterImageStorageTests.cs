using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Sts.Domain.Character.DataSources;
using Sts.Infrastructure.DataSources;
using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Sts.Api.Tests.Api;

public sealed class FileSystemCharacterImageStorageTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileSystemCharacterImageStorage _storage;

    public FileSystemCharacterImageStorageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"sts-character-image-test-{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>
            {
                ["Data:CharacterImagesPath"] = _tempDir,
            })
            .Build();

        _storage = new FileSystemCharacterImageStorage(config);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task SaveAsync_CreatesFileWithGivenExtension()
    {
        // Arrange
        var id = Guid.NewGuid();
        using var stream = new MemoryStream([1, 2, 3, 4]);

        // Act
        await _storage.SaveAsync(id, stream, ".png");

        // Assert
        var files = Directory.GetFiles(_tempDir, $"{id}.*");
        files.Should().HaveCount(1);
        Path.GetExtension(files[0]).Should().Be(".png");
    }

    [Fact]
    public async Task SaveAsync_ReplacesExistingImageWithDifferentExtension()
    {
        // Arrange
        var id = Guid.NewGuid();

        // Act — premier upload : PNG
        using (var stream1 = new MemoryStream([1, 2, 3]))
            await _storage.SaveAsync(id, stream1, ".png");

        // Deuxième upload : JPG (doit remplacer)
        using (var stream2 = new MemoryStream([4, 5, 6]))
            await _storage.SaveAsync(id, stream2, ".jpg");

        // Assert
        var files = Directory.GetFiles(_tempDir, $"{id}.*");
        files.Should().HaveCount(1, "un seul fichier doit rester après remplacement");
        Path.GetExtension(files[0]).Should().Be(".jpg");
    }

    [Fact]
    public async Task OpenReadAsync_ReturnsCorrectContentType()
    {
        // Arrange
        var id = Guid.NewGuid();
        using (var stream = new MemoryStream([1, 2, 3]))
            await _storage.SaveAsync(id, stream, ".png");

        // Act
        var image = await _storage.OpenReadAsync(id);

        // Assert
        image.Should().NotBeNull();
        image!.ContentType.Should().Be("image/png");
        await image.Content.DisposeAsync();
    }

    [Fact]
    public async Task OpenReadAsync_ReturnsNullWhenNotFound()
    {
        // Act
        var image = await _storage.OpenReadAsync(Guid.NewGuid());

        // Assert
        image.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_RemovesFile()
    {
        // Arrange
        var id = Guid.NewGuid();
        using (var stream = new MemoryStream([1, 2, 3]))
            await _storage.SaveAsync(id, stream, ".webp");

        // Act
        await _storage.DeleteAsync(id);

        // Assert
        var files = Directory.GetFiles(_tempDir, $"{id}.*");
        files.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveAsync_ThrowsOnInvalidExtension()
    {
        // Arrange
        var id = Guid.NewGuid();
        using var stream = new MemoryStream([1, 2, 3]);

        // Act + Assert
        var act = () => _storage.SaveAsync(id, stream, ".gif");
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
