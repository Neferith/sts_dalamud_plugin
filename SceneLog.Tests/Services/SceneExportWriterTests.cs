using FluentAssertions;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Services;

/// <summary>Tests de l'écriture atomique des exports en UTF-8 sans BOM.</summary>
public sealed class SceneExportWriterTests
{
    [Fact]
    public async Task EcritureReelle_PuisEcrasement()
    {
        using var dir = new TempDirectory();
        var path = Path.Combine(dir.Path, "export.md");
        var writer = new SceneExportWriter();

        await writer.WriteAsync(path, "premier jet");
        (await File.ReadAllTextAsync(path)).Should().Be("premier jet");

        await writer.WriteAsync(path, "second jet plus long");
        (await File.ReadAllTextAsync(path)).Should().Be("second jet plus long");

        File.Exists(path + ".tmp").Should().BeFalse();
    }

    [Fact]
    public async Task Utf8SansBom_AccentsPreserves()
    {
        using var dir = new TempDirectory();
        var path = Path.Combine(dir.Path, "export.md");
        var writer = new SceneExportWriter();

        await writer.WriteAsync(path, "Soirée au cantinier — déjà vu");

        var bytes = await File.ReadAllBytesAsync(path);
        bytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF });
        (await File.ReadAllTextAsync(path)).Should().Be("Soirée au cantinier — déjà vu");
    }
}
