using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>Tests de l'exporteur Markdown (lot 7.1) : échappement, étoiles, lignes sans locuteur.</summary>
public sealed class MarkdownExporterTests
{
    private static MarkdownExporter Exporter() => new(ReferenceScene.Tz, ReferenceScene.Labels);

    private static readonly ExportOptions Narrative = new(ExportStyle.Narrative, IncludeHeader: true, IncludeWorld: false);
    private static readonly ExportOptions Journal = new(ExportStyle.Journal, IncludeHeader: true, IncludeWorld: false);
    private static readonly ExportOptions NoHeader = new(ExportStyle.Narrative, IncludeHeader: false, IncludeWorld: false);

    private static SceneLine Line(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say, bool isRoll = false)
        => new([id], new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero).AddMinutes(id),
            channel, speaker, "", text, isRoll);

    private static string ExportLines(ExportOptions options, params SceneLine[] lines)
        => Exporter().Export(ReferenceScene.Scene(), new CleanedScene(lines, []), options);

    [Fact]
    public void ReferenceNarrative()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), ReferenceScene.Cleaned(), Narrative);

        output.Should().Be(ReferenceScene.ReadReference("reference-narrative.md"));
    }

    [Fact]
    public void ReferenceJournal()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), ReferenceScene.Cleaned(), Journal);

        output.Should().Be(ReferenceScene.ReadReference("reference-journal.md"));
    }

    [Fact]
    public void EchappeLesCaracteresSpeciaux()
    {
        var output = ExportLines(Narrative,
            Line(1, "C:\\tmp `code` _souligné_ <balise> [crochet] ~barré~ |spoiler|", ReferenceScene.Aria));

        output.Should().Contain("C:\\\\tmp \\`code\\` \\_souligné\\_ \\<balise\\> \\[crochet\\] \\~barré\\~ \\|spoiler\\|");
    }

    [Fact]
    public void EtoileImpaire_Echappee_EtoilePaire_Gardee()
    {
        ExportLines(Narrative, Line(1, "2 * 3", ReferenceScene.Aria))
            .Should().Contain("2 \\* 3");
        ExportLines(Narrative, Line(1, "2 * 3 * 4", ReferenceScene.Aria))
            .Should().Contain("2 * 3 * 4");
    }

    [Fact]
    public void LigneSansLocuteur_NeDevientPasTitreListeOuCitation()
    {
        var output = ExportLines(NoHeader,
            Line(1, "# Titre"),
            Line(2, "- item"),
            Line(3, "+ item"),
            Line(4, "> citation"),
            Line(5, "1. item"),
            Line(6, "12. item"));

        output.Should().Be("\\# Titre\n\n\\- item\n\n\\+ item\n\n\\> citation\n\n1\\. item\n\n12\\. item");
    }

    [Fact]
    public void ScriptDansUnMessage_Echappe()
    {
        var output = ExportLines(Narrative, Line(1, "<script>alert(1)</script>", ReferenceScene.Aria));

        output.Should().Contain("\\<script\\>alert(1)\\</script\\>");
        output.Should().NotContain("<script>");
    }

    [Fact]
    public void Alias_LeVraiNomNApparaitNullePart()
    {
        var scene = ReferenceScene.Scene(); // alias « Aria » pour Aria Volte@Ragnarok
        var cleaned = new CleanedScene(new[]
        {
            Line(1, "Bonjour.", ReferenceScene.Aria),
            Line(2, "Vous affichez un sourire.", ReferenceScene.Aria, SceneChannel.StandardEmote),
            Line(3, "Vous jetez les dés et obtenez 5!", ReferenceScene.Aria, SceneChannel.Random, isRoll: true),
            Line(4, " caresse Aria Volte@Ragnarok.", ReferenceScene.Bram, SceneChannel.Emote),
            Line(5, "Aria Volte arrive.", ReferenceScene.Bram),
        }, []);

        var output = Exporter().Export(scene, cleaned, Narrative);

        output.Should().NotContain("Aria Volte");
        output.Should().NotContain("Ragnarok");
        output.Should().Contain("Aria");
    }

    [Fact]
    public void SceneSansAucuneLigneVisible_EnTeteSeulSansException()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), new CleanedScene([], []), Narrative);

        // Aucun participant : la liste vient des lignes visibles, qui sont vides.
        output.Should().Be("# Soirée au cantinier\n\n21/12/2026 20:43 — Cantinier");
    }

    [Fact]
    public void SceneSansAucuneLigneVisible_NiEnTete_SortieVide()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), new CleanedScene([], []),
            new ExportOptions(ExportStyle.Narrative, IncludeHeader: false, IncludeWorld: false));

        output.Should().BeEmpty();
    }

    [Fact]
    public void SansEnTete_PasDeTitreNiParticipants()
    {
        var output = ExportLines(new ExportOptions(ExportStyle.Narrative, IncludeHeader: false, IncludeWorld: false),
            Line(1, "Bonjour.", ReferenceScene.Aria));

        output.Should().Be("**Aria** : Bonjour.");
    }

    [Fact]
    public void Journal_JetEtRandom_CitationEnDebutDeLigne()
    {
        // « > » n'est une citation qu'en début de ligne : il passe devant le préfixe.
        var output = ExportLines(Journal,
            Line(1, "Vous jetez les dés et obtenez 5!", ReferenceScene.Aria, SceneChannel.Random, isRoll: true),
            Line(2, "[STS] lance 1d20 : 15", ReferenceScene.Aria, SceneChannel.Say, isRoll: true));

        var lines = output.Split('\n');
        lines.Should().Contain("> [20:01] [Dé] Aria — Vous jetez les dés et obtenez 5!");
        lines.Should().Contain("> [20:02] **Aria** — \\[STS\\] lance 1d20 : 15");
    }

    [Fact]
    public void LigneSansLocuteur_ProtegeAussiEtoileEspaceEtParenthese()
    {
        var output = ExportLines(NoHeader,
            Line(1, "* item *"),   // étoiles en nombre pair : gardées, mais « * » + espace = liste
            Line(2, "1) item"));

        output.Should().Be("\\* item *\n\n1\\) item");
    }

    [Fact]
    public void TitreEtLieu_VraiNomRemplaceDansExport()
    {
        var scene = ReferenceScene.Scene();
        scene.Title = "Soirée avec Aria Volte";
        scene.Place = "Chez Aria Volte";
        var cleaned = new CleanedScene(new[] { Line(1, "Bonjour.", ReferenceScene.Bram) }, []);

        var output = Exporter().Export(scene, cleaned, Narrative);

        output.Should().NotContain("Aria Volte");
        output.Should().Contain("# Soirée avec Aria");
        output.Should().Contain("Chez Aria");
    }
}
