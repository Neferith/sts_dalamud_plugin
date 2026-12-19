using FluentAssertions;
using Sts.Api.Utils;
using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Sts.Domain.Tests.Api;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _tempDir;

    public AtomicFileTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"sts-atomic-test-{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private string TempFilePath(string name = "test.json") => Path.Combine(_tempDir, name);

    [Fact]
    public async Task WriteAllTextAsync_CreatesFileWithCorrectContent()
    {
        // Arrange
        var path = TempFilePath();
        const string content = "{\"jobs\":[]}";

        // Act
        await AtomicFile.WriteAllTextAsync(path, content);

        // Assert
        File.Exists(path).Should().BeTrue();
        (await File.ReadAllTextAsync(path)).Should().Be(content);
    }

    [Fact]
    public async Task WriteAllTextAsync_OverwritesExistingFile()
    {
        // Arrange
        var path = TempFilePath();
        await File.WriteAllTextAsync(path, "old content");

        // Act
        await AtomicFile.WriteAllTextAsync(path, "new content");

        // Assert
        (await File.ReadAllTextAsync(path)).Should().Be("new content");
    }

    [Fact]
    public async Task WriteAllTextAsync_NoTmpFileRemains()
    {
        // Arrange
        var path = TempFilePath();

        // Act
        await AtomicFile.WriteAllTextAsync(path, "content");

        // Assert
        var tmpFiles = Directory.GetFiles(_tempDir, "*.tmp");
        tmpFiles.Should().BeEmpty();
    }

    [Fact]
    public async Task WriteAllTextAsync_CrashDuringWrite_OriginalFileIntact()
    {
        // Arrange
        var path = TempFilePath();
        const string originalContent = "original content";
        await File.WriteAllTextAsync(path, originalContent);

        // Créer un RÉPERTOIRE nommé test.json.tmp pour bloquer l'écriture du fichier temporaire
        var tmpPath = path + ".tmp";
        Directory.CreateDirectory(tmpPath);

        // Act
        var act = () => AtomicFile.WriteAllTextAsync(path, "new content");

        // Assert — l'écriture du .tmp échoue (c'est un répertoire), le fichier original est intact
        await act.Should().ThrowAsync<Exception>();
        (await File.ReadAllTextAsync(path)).Should().Be(originalContent);
    }

    [Fact]
    public async Task WriteAllTextAsync_CreatesDirectoryIfNeeded()
    {
        // Arrange
        var subDir = Path.Combine(_tempDir, "subdir");
        var path = Path.Combine(subDir, "test.json");

        // Act
        await AtomicFile.WriteAllTextAsync(path, "content");

        // Assert
        File.Exists(path).Should().BeTrue();
        (await File.ReadAllTextAsync(path)).Should().Be("content");
    }
}
