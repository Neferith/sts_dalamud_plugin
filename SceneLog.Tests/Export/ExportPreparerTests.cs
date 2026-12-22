using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>
/// Tests de la préparation partagée des exports (lot 7.1) : en-tête depuis les lignes
/// VISIBLES, séparateurs de lieu, locuteur null, lignes « Vous… », style Journal.
/// </summary>
public sealed class ExportPreparerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 43, 0, TimeSpan.Zero);
    private static readonly Speaker Aria = new("Aria Volte", "Ragnarok");
    private static readonly Speaker Bram = new("Bram Keld", "Lich");

    private static readonly IReadOnlyDictionary<SceneChannel, string> Labels =
        new Dictionary<SceneChannel, string>
        {
            [SceneChannel.Say] = "Dire",
            [SceneChannel.Emote] = "Emote",
            [SceneChannel.StandardEmote] = "Emote std",
            [SceneChannel.Party] = "Équipe",
            [SceneChannel.Random] = "Dé",
        };

    private static SceneEntry E(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say, int? channelIndex = null)
        => new(id, T0.AddMinutes(id), channel, channelIndex, speaker, text);

    private static Scene Scene() => new()
    {
        Id = Guid.NewGuid(),
        Title = "Soirée",
        Place = "Cantinier",
        StartedAt = T0,
        Status = SceneStatus.Finished,
    };

    private static ExportPreparer Preparer(TimeZoneInfo? tz = null)
        => new(tz ?? TimeZoneInfo.Utc, Labels);

    private static PreparedExport Prepare(Scene scene, IReadOnlyList<SceneEntry> entries,
        ExportOptions? options = null, TimeZoneInfo? tz = null)
    {
        var cleaned = SceneCleaner.Clean(scene, entries);
        return Preparer(tz).Prepare(scene, cleaned,
            options ?? new ExportOptions(ExportStyle.Narrative, IncludeHeader: true, IncludeWorld: false));
    }

    [Fact]
    public void EnTete_ParticipantsDesdeLignesVisibles_PasLesPersonnesMasquees()
    {
        var scene = Scene();
        scene.ExcludedSpeakers.Add(Bram.Key); // Bram masqué à la lecture
        var entries = new[] { E(1, "Bonjour.", Aria), E(2, "Salut.", Bram) };

        var prepared = Prepare(scene, entries);

        prepared.Participants.Should().Equal("Aria Volte");
    }

    [Fact]
    public void EnTete_Participants_AvecAliasEtOrdreDAppearance()
    {
        var scene = Scene();
        scene.Aliases[Aria.Key] = "Aria";
        var entries = new[] { E(1, "Bonjour.", Bram), E(2, "Salut.", Aria), E(3, "Re.", Bram) };

        var prepared = Prepare(scene, entries);

        prepared.Participants.Should().Equal("Bram Keld", "Aria");
    }

    [Fact]
    public void EnTete_DateLocale_AvecFuseauInjecte()
    {
        var tz = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(2), "Test", "Test");
        var scene = Scene(); // StartedAt = 20:43 UTC → 22:43 en UTC+2

        var prepared = Prepare(scene, [E(1, "Bonjour.", Aria)], tz: tz);

        prepared.Date.Should().Be("21/12/2026 22:43");
    }

    [Fact]
    public void EnTete_SansHeader_PasDeDateNiParticipants()
    {
        var prepared = Prepare(Scene(), [E(1, "Bonjour.", Aria)],
            new ExportOptions(ExportStyle.Narrative, IncludeHeader: false, IncludeWorld: false));

        prepared.Date.Should().BeNull();
        prepared.Participants.Should().BeEmpty();
    }

    [Fact]
    public void PlaceChange_SeparatorSansHeureNiNomNiCanal()
    {
        var entries = new[]
        {
            E(1, "Bonjour.", Aria),
            E(2, "Taverne", null, SceneChannel.PlaceChange),
            E(3, "Suite.", Aria),
        };

        var prepared = Prepare(Scene(), entries,
            new ExportOptions(ExportStyle.Journal, IncludeHeader: true, IncludeWorld: false));

        var place = prepared.Lines.Single(l => l.Kind == PreparedLineKind.PlaceChange);
        place.Time.Should().BeNull();
        place.DisplayName.Should().BeNull();
        place.ChannelLabel.Should().BeNull();
        place.Text.Should().Be("Taverne");
    }

    [Fact]
    public void LocuteurNull_TexteSeulSansNomVide()
    {
        var prepared = Prepare(Scene(), [E(1, "Une voix résonne.")]);

        var line = prepared.Lines.Single();
        line.Kind.Should().Be(PreparedLineKind.Plain);
        line.DisplayName.Should().BeNull();
        line.Text.Should().Be("Une voix résonne.");
    }

    [Fact]
    public void VousEmote_SansNomDansLeTexte_PrefixeParDisplayName()
    {
        var entries = new[] { E(1, "Vous affichez un sourire vicieux.", Bram, SceneChannel.StandardEmote) };

        var prepared = Prepare(Scene(), entries);

        var line = prepared.Lines.Single();
        line.Kind.Should().Be(PreparedLineKind.StandardEmote);
        line.Text.Should().Be("Bram Keld — Vous affichez un sourire vicieux.");
    }

    [Fact]
    public void VousEmote_TestFaiteSurLeTexteOrigine_AvantAlias()
    {
        // Le texte contient le VRAI nom : pas de préfixe, même si après remplacement
        // par l'alias le nom n'y apparaît plus sous sa forme originale.
        var scene = Scene();
        scene.Aliases[Aria.Key] = "Aria";
        var entries = new[] { E(1, "Aria Volte vous caresse.", Aria, SceneChannel.StandardEmote) };

        var prepared = Prepare(scene, entries);

        prepared.Lines.Single().Text.Should().Be("Aria vous caresse.");
    }

    [Fact]
    public void VousRandom_PrefixeParDisplayName()
    {
        var entries = new[] { E(1, "Vous jetez les dés et obtenez 832!", Aria, SceneChannel.Random) };

        var prepared = Prepare(Scene(), entries);

        var line = prepared.Lines.Single();
        line.Kind.Should().Be(PreparedLineKind.Random);
        line.Text.Should().Be("Aria Volte — Vous jetez les dés et obtenez 832!");
    }

    [Fact]
    public void VousEmote_SansLocuteur_RienAPrefixer()
    {
        var entries = new[] { E(1, "Vous affichez un sourire.", null, SceneChannel.StandardEmote) };

        var prepared = Prepare(Scene(), entries);

        prepared.Lines.Single().Text.Should().Be("Vous affichez un sourire.");
    }

    [Fact]
    public void Journal_HeureEtCanal_SaufSayEmoteEtPlaceChange()
    {
        var entries = new[]
        {
            E(1, "Bonjour.", Aria),
            E(2, " pose son arme.", Aria, SceneChannel.Emote),
            E(3, "Salut.", Aria, SceneChannel.Party),
        };

        var prepared = Prepare(Scene(), entries,
            new ExportOptions(ExportStyle.Journal, IncludeHeader: true, IncludeWorld: false));

        prepared.Lines[0].Time.Should().Be("20:44");
        prepared.Lines[0].ChannelLabel.Should().BeNull(); // Say
        prepared.Lines[1].ChannelLabel.Should().BeNull(); // Emote
        prepared.Lines[2].ChannelLabel.Should().Be("Équipe");
    }

    [Fact]
    public void Narrative_PasDHeureNiCanal()
    {
        var prepared = Prepare(Scene(), [E(1, "Bonjour.", Aria, SceneChannel.Party)]);

        prepared.Lines.Single().Time.Should().BeNull();
        prepared.Lines.Single().ChannelLabel.Should().BeNull();
    }

    [Fact]
    public void AliasAppliqueAToutesLesLignes_MemeCellesDunAutreLocuteur()
    {
        var scene = Scene();
        scene.Aliases[Aria.Key] = "Aria";
        var entries = new[] { E(1, "Bram Keld caresse Aria Volte@Ragnarok.", Bram) };

        var prepared = Prepare(scene, entries);

        prepared.Lines.Single().Text.Should().Be("Bram Keld caresse Aria.");
    }

    [Fact]
    public void RetourALaLigne_DevientEspace()
    {
        var prepared = Prepare(Scene(), [E(1, "ligne une\nligne deux", Aria)]);

        prepared.Lines.Single().Text.Should().Be("ligne une ligne deux");
    }

    [Fact]
    public void SceneSansAucuneLigneVisible_LignesVidesParticipantsVides()
    {
        var scene = Scene();
        scene.ExcludedSpeakers.Add(Aria.Key);
        var entries = new[] { E(1, "Bonjour.", Aria) };

        var prepared = Prepare(scene, entries);

        prepared.Lines.Should().BeEmpty();
        prepared.Participants.Should().BeEmpty();
        prepared.Title.Should().Be("Soirée");
    }

    [Fact]
    public void IncludeWorld_NomAfficheAvecMonde_SaufAlias()
    {
        var scene = Scene();
        scene.Aliases[Aria.Key] = "Aria";
        var entries = new[] { E(1, "Bonjour.", Aria), E(2, "Salut.", Bram) };

        var prepared = Prepare(scene, entries,
            new ExportOptions(ExportStyle.Narrative, IncludeHeader: true, IncludeWorld: true));

        prepared.Participants.Should().Equal("Aria", "Bram Keld@Lich");
        prepared.Lines[0].DisplayName.Should().Be("Aria");
        prepared.Lines[1].DisplayName.Should().Be("Bram Keld@Lich");
    }

    [Fact]
    public void Jets_ClassesRollEtRandom()
    {
        var entries = new[]
        {
            E(1, "[STS] Aria Volte lance 1d20 : 15", Aria),
            E(2, "Vous jetez les dés et obtenez 832!", Aria, SceneChannel.Random),
        };

        var prepared = Prepare(Scene(), entries);

        prepared.Lines[0].Kind.Should().Be(PreparedLineKind.Roll);
        prepared.Lines[1].Kind.Should().Be(PreparedLineKind.Random);
    }

    [Fact]
    public void VousEmote_AliasContenantLeNomDunAutre_PasDeDoubleRemplacement()
    {
        // L'alias d'Aria est « Bram Keld », nom réel d'une autre personne (alias « Bram »).
        // Le préfixe est ajouté APRÈS le remplacement : il ne doit pas être re-traité.
        var scene = Scene();
        scene.Aliases[Aria.Key] = "Bram Keld";
        scene.Aliases[Bram.Key] = "Bram";
        var entries = new[] { E(1, "Vous affichez un sourire.", Aria, SceneChannel.StandardEmote) };

        var prepared = Prepare(scene, entries);

        prepared.Lines.Single().Text.Should().Be("Bram Keld — Vous affichez un sourire.");
    }

    [Fact]
    public void TitreEtLieu_VraiNomRemplaceParAlias()
    {
        var scene = Scene();
        scene.Title = "Soirée avec Aria Volte";
        scene.Place = "Chez Aria Volte@Ragnarok";
        scene.Aliases[Aria.Key] = "Aria";
        var entries = new[] { E(1, "Bonjour.", Bram) };

        var prepared = Prepare(scene, entries);

        prepared.Title.Should().Be("Soirée avec Aria");
        prepared.Place.Should().Be("Chez Aria");
    }
}
