using System.Text.RegularExpressions;
using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Windows;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>
/// Tests de l'aperçu HTML mis en forme (lot 8.5) : ExportPreviewBuilder transforme
/// un PreparedExport en éléments (types, préfixes, noms, index de couleur, texte
/// composé comme le HTML), troncature à 200 lignes, en-tête non compté, alias,
/// parité des index de couleur avec le HTML, palette sombre (distincte, contraste).
/// Noms inventés uniquement.
/// </summary>
public sealed class ExportPreviewBuilderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 43, 0, TimeSpan.Zero);

    private static readonly IReadOnlyDictionary<SceneChannel, string> Labels =
        new Dictionary<SceneChannel, string>
        {
            [SceneChannel.Say] = "Dire",
            [SceneChannel.Emote] = "Emote",
            [SceneChannel.StandardEmote] = "Emote std",
            [SceneChannel.Random] = "Dé",
        };

    private static PreparedLine L(PreparedLineKind kind, string? time, string? channel, string? name, string text)
        => new(kind, time, channel, name, text);

    private static PreparedExport P(IReadOnlyList<PreparedLine> lines, string? date = "21/12/2026 20:43",
        string? place = "Cantinier", string title = "Soirée", IReadOnlyList<string>? participants = null)
        => new(title, date, place, participants ?? (IReadOnlyList<string>)[], lines);

    // ---------------------------------------------------------------- Types de ligne

    [Fact]
    public void Parole_Journal_PrefixeHeureEtCanal_NomEtCouleur()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.Speech, "20:44", "Dire", "Aria", "Bonjour.")], date: null));

        var e = preview.Elements.Should().ContainSingle().Subject;
        e.Kind.Should().Be(ExportPreviewElementKind.Line);
        e.Prefix.Should().Be("[20:44] [Dire] ");
        e.Name.Should().Be("Aria");
        e.ColorIndex.Should().Be(0);
        e.Text.Should().Be("[20:44] [Dire] Aria : Bonjour.");
    }

    [Fact]
    public void Parole_Recit_SansPrefixe()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.Speech, null, null, "Aria", "Bonjour.")], date: null));

        var e = preview.Elements.Should().ContainSingle().Subject;
        e.Prefix.Should().Be("");
        e.Text.Should().Be("Aria : Bonjour.");
    }

    [Fact]
    public void Emote_EspaceGarantieEntreNomEtTexte()
    {
        var preview = ExportPreviewBuilder.Build(P(
        [
            L(PreparedLineKind.Emote, null, null, "Aria", "pose son arme."),
            L(PreparedLineKind.Emote, null, null, "Aria", " sourit."),
        ], date: null));

        preview.Elements[0].Text.Should().Be("Aria pose son arme.");
        preview.Elements[1].Text.Should().Be("Aria sourit."); // pas de double espace
        preview.Elements[0].Name.Should().Be("Aria");
    }

    [Fact]
    public void EmoteStandard_TexteSeulSansNom_MemeEnJournal()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.StandardEmote, "20:47", "Emote std", null, "Aria — Vous affichez un sourire.")],
            date: null));

        var e = preview.Elements.Should().ContainSingle().Subject;
        e.Kind.Should().Be(ExportPreviewElementKind.Line);
        e.Name.Should().BeNull();
        e.ColorIndex.Should().Be(-1);
        e.Text.Should().Be("[20:47] [Emote std] Aria — Vous affichez un sourire.");
    }

    [Fact]
    public void JetSts_CitationAvecNom()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.Roll, "20:48", "Dé", "Aria", "[STS] lance 1d20 : 15")], date: null));

        var e = preview.Elements.Should().ContainSingle().Subject;
        e.Kind.Should().Be(ExportPreviewElementKind.Quote);
        e.Name.Should().Be("Aria");
        e.Text.Should().Be("[20:48] [Dé] Aria — [STS] lance 1d20 : 15");
    }

    [Fact]
    public void Random_CitationSansNom()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.Random, "20:49", "Dé", null, "Vous jetez les dés et obtenez 832!")], date: null));

        var e = preview.Elements.Should().ContainSingle().Subject;
        e.Kind.Should().Be(ExportPreviewElementKind.Quote);
        e.Name.Should().BeNull();
        e.Text.Should().Be("[20:49] [Dé] Vous jetez les dés et obtenez 832!");
    }

    [Fact]
    public void LocuteurNull_TexteSeul()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.Plain, "20:50", null, null, "Une voix résonne.")], date: null));

        var e = preview.Elements.Should().ContainSingle().Subject;
        e.Kind.Should().Be(ExportPreviewElementKind.Line);
        e.Name.Should().BeNull();
        e.Text.Should().Be("[20:50] Une voix résonne.");
    }

    [Fact]
    public void ChangementDeLieu_Separateur_SansPrefixeNiNom_MemeEnJournal()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.PlaceChange, null, null, null, "Taverne")], date: null));

        var e = preview.Elements.Should().ContainSingle().Subject;
        e.Kind.Should().Be(ExportPreviewElementKind.Place);
        e.Text.Should().Be("— Taverne —");
        e.Prefix.Should().Be("");
        e.Name.Should().BeNull();
    }

    [Fact]
    public void Couleurs_SelonOrdreDAppearanceDesNoms()
    {
        var preview = ExportPreviewBuilder.Build(P(
        [
            L(PreparedLineKind.Speech, null, null, "Bram", "un"),
            L(PreparedLineKind.Speech, null, null, "Aria", "deux"),
            L(PreparedLineKind.Speech, null, null, "Bram", "trois"),
        ], date: null));

        preview.Elements[0].ColorIndex.Should().Be(0); // Bram en premier
        preview.Elements[1].ColorIndex.Should().Be(1); // Aria ensuite
        preview.Elements[2].ColorIndex.Should().Be(0); // Bram retrouve sa couleur
    }

    // ---------------------------------------------------------------- En-tête

    [Fact]
    public void EnTetePresent_TitreDateLieuParticipants()
    {
        var preview = ExportPreviewBuilder.Build(P([], participants: new[] { "Aria", "Bram" }));

        preview.Elements.Select(e => e.Kind).Should().Equal(
            ExportPreviewElementKind.Title,
            ExportPreviewElementKind.Meta,
            ExportPreviewElementKind.Participants);
        preview.Elements[0].Text.Should().Be("Soirée");
        preview.Elements[1].Text.Should().Be("21/12/2026 20:43 — Cantinier");
        preview.Elements[2].Text.Should().Be("Participants : Aria, Bram");
    }

    [Fact]
    public void EnTeteAbsent_AucunElementDenTete()
    {
        var preview = ExportPreviewBuilder.Build(P(
            [L(PreparedLineKind.Plain, null, null, null, "texte")], date: null));

        preview.Elements.Should().ContainSingle();
        preview.Elements[0].Kind.Should().Be(ExportPreviewElementKind.Line);
    }

    [Fact]
    public void SceneSansLieu_DateSeuleSansTiret()
    {
        var preview = ExportPreviewBuilder.Build(P([], place: null));

        preview.Elements[1].Text.Should().Be("21/12/2026 20:43");
    }

    [Fact]
    public void TitreVide_PasDelementTitre()
    {
        var preview = ExportPreviewBuilder.Build(P([], title: "  "));

        preview.Elements.Select(e => e.Kind).Should().NotContain(ExportPreviewElementKind.Title);
    }

    [Fact]
    public void SansParticipants_PasDelementParticipants()
    {
        var preview = ExportPreviewBuilder.Build(P([]));

        preview.Elements.Select(e => e.Kind).Should().NotContain(ExportPreviewElementKind.Participants);
    }

    // ---------------------------------------------------------------- Troncature

    [Fact]
    public void DeuxCentsLignes_PasTronque_EnTeteNonCompte()
    {
        var lines = Enumerable.Range(1, 200)
            .Select(i => L(PreparedLineKind.Plain, null, null, null, $"ligne {i}"))
            .ToList();

        var preview = ExportPreviewBuilder.Build(P(lines, participants: new[] { "Aria" }));

        preview.Truncated.Should().BeFalse();
        preview.Elements.Should().HaveCount(203); // 3 en-tête (titre, date, participants) + 200 lignes
    }

    [Fact]
    public void DeuxCentUnLignes_TronqueALa200e_EnTeteNonCompte()
    {
        var lines = Enumerable.Range(1, 201)
            .Select(i => L(PreparedLineKind.Plain, null, null, null, $"ligne {i}"))
            .ToList();

        var preview = ExportPreviewBuilder.Build(P(lines, participants: new[] { "Aria" }));

        preview.Truncated.Should().BeTrue();
        preview.Elements.Should().HaveCount(203); // en-tête NON compté dans les 200
        preview.Elements[^1].Text.Should().Be("ligne 200");
    }

    // ---------------------------------------------------------------- Alias

    [Fact]
    public void Alias_LeVraiNomNApparaitDansAucunElement()
    {
        var aria = new Speaker("Aria Volte", "Ragnarok");
        var scene = new Scene
        {
            Id = Guid.NewGuid(),
            Title = "Soirée avec Aria Volte",
            Place = "Cantinier",
            StartedAt = T0,
            Status = SceneStatus.Finished,
            Aliases = { [aria.Key] = "Aria" },
        };
        var cleaned = new CleanedScene(new[]
        {
            new SceneLine([1], T0.AddMinutes(1), SceneChannel.Say, aria, "Aria", "Bonjour.", false),
            new SceneLine([2], T0.AddMinutes(2), SceneChannel.Say, aria, "Aria", "Merci Aria Volte !", false),
        }, []);
        var prepared = new ExportPreparer(TimeZoneInfo.Utc, Labels)
            .Prepare(scene, cleaned, new ExportOptions(ExportStyle.Narrative, IncludeHeader: true, IncludeWorld: false));

        var preview = ExportPreviewBuilder.Build(prepared);

        foreach (var element in preview.Elements)
        {
            element.Text.Should().NotContain("Aria Volte");
            if (element.Name is not null)
                element.Name.Should().NotContain("Aria Volte");
        }
        preview.Elements.Should().Contain(e => e.Text.Contains("Aria : Bonjour."));
        preview.Elements.Should().Contain(e => e.Text.Contains("Merci Aria !"));
    }

    // ---------------------------------------------------------------- Parité HTML

    [Fact]
    public void MemesIndexDeCouleurDansApercuEtHtml_AvecNeufPersonnes()
    {
        var names = new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India" };
        var scene = new Scene
        {
            Id = Guid.NewGuid(),
            Title = "Soirée",
            StartedAt = T0,
            Status = SceneStatus.Finished,
        };
        var lines = names.Select((n, i) =>
        {
            var speaker = new Speaker(n, "Monde");
            return new SceneLine([i + 1], T0.AddMinutes(i + 1), SceneChannel.Say, speaker, n, $"ligne {i + 1}", false);
        }).ToList();
        var options = new ExportOptions(ExportStyle.Narrative, IncludeHeader: true, IncludeWorld: false);
        var prepared = new ExportPreparer(TimeZoneInfo.Utc, Labels)
            .Prepare(scene, new CleanedScene(lines, []), options);

        var html = new HtmlExporter(TimeZoneInfo.Utc, Labels).ExportPrepared(prepared);
        var preview = ExportPreviewBuilder.Build(prepared);

        // Index lus dans le HTML : <span class="name cN">Nom</span>.
        var htmlIndexes = new Dictionary<string, int>();
        foreach (Match m in Regex.Matches(html, "<span class=\"name c(\\d)\">([^<]+)</span>"))
            htmlIndexes[m.Groups[2].Value] = int.Parse(m.Groups[1].Value);

        htmlIndexes.Should().HaveCount(9);
        foreach (var element in preview.Elements.Where(e => e.Name is not null))
            htmlIndexes[element.Name!].Should().Be(element.ColorIndex,
                $"l'aperçu et le HTML doivent attribuer la même couleur à {element.Name}");

        // 9e personne : 8 % 8 = 0, la palette cycle comme dans le HTML.
        preview.Elements.Last(e => e.Name == "India").ColorIndex.Should().Be(0);
    }

    // ---------------------------------------------------------------- Palette sombre

    [Fact]
    public void PaletteSombre_HuitCouleursToutesDifferentes()
    {
        ExportNamePalette.DarkRgb.Should().HaveCount(8);
        ExportNamePalette.DarkRgb.Distinct().Should().HaveCount(8);
    }

    [Fact]
    public void PaletteSombre_ContrasteDemiDouzeAuMoinsSurLeFondSombre()
    {
        foreach (var rgb in ExportNamePalette.DarkRgb)
        {
            var ratio = SpeakerColors.ContrastRatio(UiColors.FromHex(rgb), UiColors.ReaderBackground);
            ratio.Should().BeGreaterThanOrEqualTo(4.5, $"la couleur #{rgb:x6} doit rester lisible sur #131315");
        }
    }
}
