using FluentAssertions;
using SceneLog.Domain.Export;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>Tests du nom de fichier d'export (lot 7.1) : caractères interdits, noms réservés, titre vide.</summary>
public sealed class ExportFileNameTests
{
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 21, 20, 43, 0, TimeSpan.Zero);

    [Fact]
    public void Build_Format_DateTitreExtension()
    {
        ExportFileName.Build(StartedAt, TimeZoneInfo.Utc, "Soirée au cantinier", "md")
            .Should().Be("2026-12-21 - Soirée au cantinier.md");
    }

    [Fact]
    public void Build_DateLocale_AvecFuseauInjecte()
    {
        var tz = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-5), "Test", "Test");
        // 20:43 UTC → 15:43 en UTC-5, même jour.
        ExportFileName.Build(StartedAt, tz, "Titre", "html")
            .Should().Be("2026-12-21 - Titre.html");
    }

    [Fact]
    public void SanitizeTitle_CaracteresInterdits_Retires()
    {
        ExportFileName.SanitizeTitle("a/b:c").Should().Be("abc");
        ExportFileName.SanitizeTitle("a<b>c:d/e\\f|g?h*i").Should().Be("abcdefghi");
    }

    [Fact]
    public void SanitizeTitle_PointsEtEspacesFinaux_Retires()
    {
        ExportFileName.SanitizeTitle("abc. ").Should().Be("abc");
        ExportFileName.SanitizeTitle("abc...").Should().Be("abc");
    }

    [Fact]
    public void SanitizeTitle_NomReserve_Suffixe()
    {
        ExportFileName.SanitizeTitle("CON").Should().Be("CON_");
        ExportFileName.SanitizeTitle("con").Should().Be("con_");
        ExportFileName.SanitizeTitle("NUL").Should().Be("NUL_");
        ExportFileName.SanitizeTitle("COM1").Should().Be("COM1_");
        ExportFileName.SanitizeTitle("LPT9").Should().Be("LPT9_");
        ExportFileName.SanitizeTitle("CONS").Should().Be("CONS"); // pas réservé
    }

    [Fact]
    public void SanitizeTitle_TitreVide_Fallback()
    {
        ExportFileName.SanitizeTitle("").Should().Be("Scène");
        ExportFileName.SanitizeTitle("   ").Should().Be("Scène");
        ExportFileName.SanitizeTitle("///").Should().Be("Scène");
    }

    [Fact]
    public void SanitizeTitle_80CaracteresMaximum()
    {
        var title = new string('x', 100);
        ExportFileName.SanitizeTitle(title).Should().HaveLength(80);
    }

    [Fact]
    public void SanitizeTitle_Troncature_PuisPointsFinauxRetires()
    {
        var title = new string('x', 79) + ". " + new string('y', 20);
        var sanitized = ExportFileName.SanitizeTitle(title);
        (sanitized.Length <= 80).Should().BeTrue();
        sanitized.Should().NotEndWith(" ");
        sanitized.Should().NotEndWith(".");
    }

    [Fact]
    public void SanitizeTitle_EmojiNonCoupeALaTroncature()
    {
        // 79 « x » puis un emoji (paire de substitution) : tronquer à 80 couperait
        // la paire → reculer d'un caractère.
        var title = new string('x', 79) + "😀" + "abc";

        var sanitized = ExportFileName.SanitizeTitle(title);

        sanitized.Should().HaveLength(79);
        sanitized.Should().NotContain("😀");
        (sanitized.Length == 0 || !char.IsHighSurrogate(sanitized[^1])).Should().BeTrue();
    }

    [Fact]
    public void SanitizeTitle_EspacesEnTete_Retires()
    {
        ExportFileName.SanitizeTitle("  abc").Should().Be("abc");
    }

    [Fact]
    public void SanitizeTitle_EspacesMultiples_ReduitsAAuneSeule()
    {
        // « : » est retiré, laissant deux espaces : il faut les réduire.
        ExportFileName.SanitizeTitle("DEMO : la nuit").Should().Be("DEMO la nuit");
        ExportFileName.SanitizeTitle("a  b   c").Should().Be("a b c");
    }

    // ---------------------------------------------------------------- EnsureExtension (lot 7.2 fix)

    [Fact]
    public void EnsureExtension_SansExtension_AjouteLesTroisFormats()
    {
        ExportFileName.EnsureExtension("/tmp/scene", "md").Should().Be("/tmp/scene.md");
        ExportFileName.EnsureExtension("/tmp/scene", "html").Should().Be("/tmp/scene.html");
        ExportFileName.EnsureExtension("/tmp/scene", "txt").Should().Be("/tmp/scene.txt");
    }

    [Fact]
    public void EnsureExtension_AvecExtension_Inchange()
    {
        ExportFileName.EnsureExtension("/tmp/scene.md", "md").Should().Be("/tmp/scene.md");
        ExportFileName.EnsureExtension("/tmp/scene.html", ".html").Should().Be("/tmp/scene.html");
        ExportFileName.EnsureExtension("/tmp/scene.txt", "txt").Should().Be("/tmp/scene.txt");
    }

    [Fact]
    public void EnsureExtension_CasseDifferente_Inchange()
    {
        ExportFileName.EnsureExtension("/tmp/scene.HTML", "html").Should().Be("/tmp/scene.HTML");
        ExportFileName.EnsureExtension("/tmp/scene.Md", "md").Should().Be("/tmp/scene.Md");
        ExportFileName.EnsureExtension("/tmp/scene.TXT", ".txt").Should().Be("/tmp/scene.TXT");
    }

    [Fact]
    public void EnsureExtension_NomContenantUnPoint_AjouteALaFin()
    {
        // « M. Dupont » : ne pas couper au dernier point, ajouter l'extension à la fin.
        ExportFileName.EnsureExtension("/tmp/M. Dupont", "html").Should().Be("/tmp/M. Dupont.html");
        ExportFileName.EnsureExtension("/tmp/M. Dupont.md", "md").Should().Be("/tmp/M. Dupont.md");
        ExportFileName.EnsureExtension("/tmp/scene.md", "html").Should().Be("/tmp/scene.md.html");
    }
}
