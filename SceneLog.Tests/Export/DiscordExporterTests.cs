using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>Tests de l'exporteur Discord et de sa découpe en blocs.</summary>
public sealed class DiscordExporterTests
{
    private static DiscordExporter Exporter() => new(ReferenceScene.Tz, ReferenceScene.Labels);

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

        output.Should().Be(ReferenceScene.ReadReference("reference-narrative.discord.txt"));
    }

    [Fact]
    public void ReferenceJournal()
    {
        var output = Exporter().Export(ReferenceScene.Scene(), ReferenceScene.Cleaned(), Journal);

        output.Should().Be(ReferenceScene.ReadReference("reference-journal.discord.txt"));
    }

    [Fact]
    public void Everyone_ZeroWidthSpaceApresChaqueArobase()
    {
        var output = ExportLines(NoHeader, Line(1, "hello @everyone et @here", ReferenceScene.Aria));

        output.Should().Contain("@\u200Beveryone");
        output.Should().Contain("@\u200Bhere");
        output.Should().NotContain("@everyone");
    }

    [Fact]
    public void CrochetsNonEchappes_ContrairementAuMarkdown()
    {
        var output = ExportLines(NoHeader, Line(1, "[STS] test", ReferenceScene.Aria, isRoll: true));

        output.Should().Contain("[STS] test");
        output.Should().NotContain("\\[STS\\]");
    }


    [Fact]
    public void Split_Blocs1900Max_AucunBlocVide()
    {
        var lines = string.Join("\n", Enumerable.Range(1, 200).Select(i => $"ligne {i} " + new string('x', 50)));

        var blocks = Exporter().Split(lines);

        blocks.Should().HaveCountGreaterThan(1);
        blocks.Should().OnlyContain(b => b.Length <= 1900);
        blocks.Should().OnlyContain(b => b.Length > 0);
        string.Join("\n", blocks).Should().Be(lines);
    }

    [Fact]
    public void Split_LigneDe5000Caracteres_CoupéeÀUneEspace()
    {
        var line = string.Join(" ", Enumerable.Range(1, 1700).Select(_ => "mot")) + " FIN";
        line.Length.Should().BeGreaterThan(5000);

        var blocks = Exporter().Split(line);

        blocks.Should().HaveCountGreaterThan(2);
        blocks.Should().OnlyContain(b => b.Length <= 1900);
        string.Join(" ", blocks).Should().Be(line);
    }

    [Fact]
    public void Split_SansEspace_CoupeQuandMême()
    {
        var line = new string('a', 5000);

        var blocks = Exporter().Split(line);

        blocks.Should().HaveCount(3);
        blocks.Should().OnlyContain(b => b.Length <= 1900);
        string.Join("", blocks).Should().Be(line);
    }

    [Fact]
    public void Split_EmojiALaLimite_PasDePaireDeSubstitutionCassée()
    {
        // 1899 « a » puis un emoji (paire de substitution) à cheval sur la limite 1900.
        var emoji = "😀";
        var line = new string('a', 1899) + emoji + new string('b', 100);

        var blocks = Exporter().Split(line);

        blocks.Should().OnlyContain(b => b.Length <= 1900);
        foreach (var b in blocks)
        {
            if (b.Length > 0 && char.IsHighSurrogate(b[^1]))
                throw new Xunit.Sdk.XunitException("Bloc terminant par une haute substitut.");
            if (b.Length > 0 && char.IsLowSurrogate(b[0]))
                throw new Xunit.Sdk.XunitException("Bloc commençant par une basse substitut.");
        }
        string.Join("", blocks).Should().Be(line);
    }

    [Fact]
    public void Split_SéquenceÉchappement_JamaisCoupée()
    {
        // « \* » (étoile échappée) à cheval sur la limite : ne pas couper entre \ et *.
        var line = new string('a', 1899) + "\\*" + new string('b', 100);

        var blocks = Exporter().Split(line);

        blocks.Should().OnlyContain(b => b.Length <= 1900);
        foreach (var b in blocks)
        {
            var trailingBackslashes = b.Length - b.TrimEnd('\\').Length;
            if (trailingBackslashes % 2 == 1)
                throw new Xunit.Sdk.XunitException("Bloc terminant par une séquence d'échappement coupée.");
        }
        string.Join("", blocks).Should().Be(line);
    }

    [Fact]
    public void Split_LigneCoupée_GardeSaMiseEnForme_GrasEtCitation()
    {
        var line = "> **gras " + new string('x', 2000) + "** fin";

        var blocks = Exporter().Split(line);

        blocks.Should().HaveCountGreaterThan(1);
        blocks[0].Should().EndWith("**");
        blocks[1].Should().StartWith("> **");
        blocks.Should().OnlyContain(b => b.Length <= 1900);
    }

    [Fact]
    public void Split_LigneCoupée_GardeSaMiseEnForme_Italique()
    {
        var line = "_" + new string('x', 2000) + "_";

        var blocks = Exporter().Split(line);

        blocks[0].Should().EndWith("_");
        blocks[1].Should().StartWith("_");
    }

    [Fact]
    public void Split_LigneCoupée_RépèteLaCitation()
    {
        var line = "> " + new string('x', 2000);

        var blocks = Exporter().Split(line);

        blocks[1].Should().StartWith("> ");
    }

    [Fact]
    public void Split_ItaliqueEcritParUnJoueur_SuiviEntreBlocs()
    {
        // Aux limites, la découpe referme et rouvre l'italique sans couper les marqueurs.
        var line = "*" + new string('x', 2000) + "*";

        var blocks = Exporter().Split(line);

        blocks[0].Should().EndWith("*");
        blocks[1].Should().StartWith("*");
        blocks.Should().OnlyContain(b => b.Length <= 1900);
    }

    [Fact]
    public void Split_NeCoupePasEntreLesDeuxEtoiles()
    {
        // « ** » à cheval sur la limite : la paire doit rester entière.
        var line = new string('a', 1899) + "**" + new string('b', 100);

        var blocks = Exporter().Split(line);

        string.Join("", blocks).Should().Be(line);
        blocks[0].Should().NotEndWith("*");
        blocks[1].Should().StartWith("**");
    }

    [Fact]
    public async Task Split_EtoilesMalAppariees_FinGarantie()
    {
        // Garde-fou temporel : une boucle infinie doit faire échouer le test, pas suspendre le runner.
        var inputs = new[]
        {
            MixStars(withSpaces: true),
            MixStars(withSpaces: false),
        };

        foreach (var line in inputs)
        {
            var task = Task.Run(() => Exporter().Split(line));
            var finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(10)));
            finished.Should().Be(task, "la découpe ne doit jamais boucler sans fin");

            var blocks = await task;
            blocks.Should().OnlyContain(b => b.Length <= 1900);
            blocks.Should().OnlyContain(b => b.Length > 0);
            blocks.Count.Should().BeLessThan(100);
        }
    }

    private static string MixStars(bool withSpaces)
    {
        var sb = new System.Text.StringBuilder();
        var rnd = new Random(42);
        while (sb.Length < 5000)
        {
            // Des marqueurs alternés font grandir la pile sans dépilement.
            sb.Append(rnd.Next(2) == 0 ? "*" : "**");
            sb.Append(withSpaces ? " " : "_");
        }
        return sb.ToString(0, 5000);
    }
}
