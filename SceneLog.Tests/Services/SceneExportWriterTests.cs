using FluentAssertions;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.Services;

/// <summary>
/// Tests de l'écriture d'export sur un vrai dossier temporaire (lot 7.2) :
/// UTF-8 sans BOM, écriture atomique, écrasement compris.
/// </summary>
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

        // Écrasement : le fichier existe déjà.
        await writer.WriteAsync(path, "second jet plus long");
        (await File.ReadAllTextAsync(path)).Should().Be("second jet plus long");

        // Pas de fichier temporaire résiduel.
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
        // Pas de BOM UTF-8 (EF BB BF) en tête.
        bytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF });
        (await File.ReadAllTextAsync(path)).Should().Be("Soirée au cantinier — déjà vu");
    }
}
