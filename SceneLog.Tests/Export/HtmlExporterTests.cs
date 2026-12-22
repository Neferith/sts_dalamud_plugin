using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>Tests de l'exporteur HTML (lot 7.1) : encodage systématique, autonomie, couleurs.</summary>
public sealed class HtmlExporterTests
{
    private static HtmlExporter Exporter() => new(ReferenceScene.Tz, ReferenceScene.Labels);

    private static readonly ExportOptions Narrative = new(ExportStyle.Narrative, IncludeHeader: true, IncludeWorld: false);
    private static readonly ExportOptions Journal = new(ExportStyle.Journal, IncludeHeader: true, IncludeWorld: false);

    private static SceneLine Line(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say, bool isRoll = false)
        => new([id], new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero).AddMinutes(id),
            channel, speaker, "", text, isRoll);

    [Fact]
    public void ReferenceNarrative()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), ReferenceScene.Cleaned(), Narrative);

        output.Should().Be(ReferenceScene.ReadReference("reference-narrative.html"));
    }

    [Fact]
    public void ReferenceJournal()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), ReferenceScene.Cleaned(), Journal);

        output.Should().Be(ReferenceScene.ReadReference("reference-journal.html"));
    }

    [Fact]
    public void ScriptDansUnMessageEtDansUnNom_ToujoursEncode()
    {
        var speaker = new Speaker("<b>Gras</b>", "Monde");
        var cleaned = new CleanedScene(new[]
        {
            Line(1, "<script>alert(1)</script>", speaker),
        }, []);

        var output = Exporter().Export(ReferenceScene.Scene(), cleaned, Narrative);

        output.Should().NotContain("<script>");
        output.Should().NotContain("<b>Gras</b>");
        output.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;");
        output.Should().Contain("&lt;b&gt;Gras&lt;/b&gt;");
    }

    [Fact]
    public void AucunScriptAucuneRessourceExterne()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), ReferenceScene.Cleaned(), Narrative);

        output.Should().NotContain("<script");
        output.Should().NotContain("src=");
        output.Should().NotContain("http://");
        output.Should().NotContain("https://");
        output.Should().NotContain("@import");
    }

    [Fact]
    public void CouleursDesNoms_SelonOrdreDAppearance()
    {
        var cleaned = new CleanedScene(new[]
        {
            Line(1, "Bonjour.", ReferenceScene.Bram),
            Line(2, "Salut.", ReferenceScene.Aria),
        }, []);

        var output = Exporter().Export(ReferenceScene.Scene(), cleaned, Narrative);

        // Bram apparaît en premier : c0. Aria (alias « Aria ») ensuite : c1.
        output.Should().Contain("<span class=\"name c0\">Bram Keld</span>");
        output.Should().Contain("<span class=\"name c1\">Aria</span>");
    }

    [Fact]
    public void SceneSansAucuneLigneVisible_SansException()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), new CleanedScene([], []), Narrative);

        // WebUtility.HtmlEncode encode les accents Latin-1 en entités numériques.
        output.Should().Contain("<h1>Soir&#233;e au cantinier</h1>");
        output.Should().NotContain("class=\"line\"");
    }
}
