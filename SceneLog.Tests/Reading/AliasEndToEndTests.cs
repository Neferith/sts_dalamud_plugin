using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using Xunit;

namespace SceneLog.Tests.Reading;

/// <summary>
/// Tests d'alias DE BOUT EN BOUT (retouche 8.3) : SetAlias → SceneViewCoordinator →
/// SceneCleaner → BuildRows → SceneRowText.Format. Scène contenant parole, emote
/// (sans espace de tête, comme après TextSanitizer), émote standard, /random, jet STS,
/// ligne masquée et deux homonymes.
/// - alias posé : le vrai nom n'apparaît plus dans aucune ligne ;
/// - alias retiré : il revient partout ;
/// - alias sur un seul des homonymes : l'autre garde son nom (même dans son texte).
/// </summary>
public sealed class AliasEndToEndTests
{
    private static readonly Guid SceneId = Guid.NewGuid();
    private static readonly Speaker AriaR = new("Aria Volte", "Ragnarok");
    private static readonly Speaker AriaL = new("Aria Volte", "Lich"); // homonyme
    private static readonly Speaker Bruno = new("Bruno Dag", "Lich");
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 20, 0, 0, TimeSpan.Zero);

    private static SceneEntry Entry(int id, SceneChannel channel, Speaker speaker, string text)
        => new(id, T0.AddSeconds(id), channel, null, speaker, text);

    /// <summary>Scène fixture : tous les types de lignes + une ligne masquée + deux homonymes.</summary>
    private static Scene Fixture(bool withHomonymLine = false)
    {
        var scene = new Scene
        {
            Id = SceneId,
            SchemaVersion = 1,
            Title = "Scène test",
            Place = "Taverne du Quai",
            StartedAt = T0,
            Status = SceneStatus.Finished,
            EntryCount = withHomonymLine ? 7 : 6,
            Speakers = [AriaR, AriaL, Bruno],
            Overrides = new Dictionary<int, EntryOverride> { [6] = EntryOverride.Hide },
        };
        return scene;
    }

    private static SceneEntry[] FixtureEntries(bool withHomonymLine = false)
    {
        var entries = new List<SceneEntry>
        {
            Entry(1, SceneChannel.Say, AriaR, "Bonjour tout le monde !"),                    // parole
            Entry(2, SceneChannel.Emote, AriaR, "pose sa lanterne"),                          // emote SANS espace de tête
            Entry(3, SceneChannel.StandardEmote, AriaR, "Vous affichez un sourire vicieux."), // émote standard
            Entry(4, SceneChannel.Random, AriaR, "Vous jetez les dés et obtenez 832!"),       // /random
            Entry(5, SceneChannel.Say, Bruno, "[STS] Jet de dés : 42"),                       // jet STS
            Entry(6, SceneChannel.Say, AriaR, "une confidence"),                              // ligne masquée (override)
        };
        if (withHomonymLine)
            entries.Add(Entry(7, SceneChannel.StandardEmote, AriaL, "Aria Volte sourit."));    // l'autre homonyme, nom DANS le texte
        return entries.ToArray();
    }

    private static SceneViewCoordinator LoadCoordinator(Scene scene, SceneEntry[] entries)
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(scene.Id);
        var load = c.BeginLoad(incremental: false);
        var apply = c.TryCompleteLoad(load, scene.Id, new SceneEntriesPage(entries, 0, 0), [], scene, out var recalc);
        apply.Should().Be(LoadApply.Applied);
        recalc.Should().NotBeNull();
        ApplyRecalc(c, recalc!);
        return c;
    }

    private static void ApplyRecalc(SceneViewCoordinator c, RecalcRequest recalc)
    {
        var cleaned = SceneCleaner.Clean(recalc.Scene, recalc.Entries);
        var rows = SceneReading.BuildRows(recalc.Scene, cleaned, recalc.Entries, showHidden: true);
        c.TryCompleteRecalc(recalc, rows, out _).Should().BeTrue();
    }

    /// <summary>Copie profonde de la scène (le coordinateur garde la référence passée).</summary>
    private static Scene CopyOf(Scene source) => new()
    {
        SchemaVersion = source.SchemaVersion,
        Id = source.Id,
        Title = source.Title,
        Place = source.Place,
        StartGamePlace = source.StartGamePlace,
        StartedAt = source.StartedAt,
        EndedAt = source.EndedAt,
        Status = source.Status,
        EntryCount = source.EntryCount,
        Speakers = new List<Speaker>(source.Speakers),
        ExcludedSpeakers = new HashSet<string>(source.ExcludedSpeakers),
        ExcludedChannels = new HashSet<SceneChannel>(source.ExcludedChannels),
        ParticipantMode = source.ParticipantMode,
        SelectedParticipants = new List<Speaker>(source.SelectedParticipants),
        Aliases = new Dictionary<string, string>(source.Aliases),
        Overrides = new Dictionary<int, EntryOverride>(source.Overrides),
        Cleaning = source.Cleaning.Copy(),
    };

    private static void ApplyAlias(SceneViewCoordinator c, string key, string? alias)
    {
        var mod = c.BeginModification();
        var updated = CopyOf(c.Scene!);
        SceneReadingModifiers.SetAlias(updated, key, alias);
        c.TryCompleteModification(mod, SceneId, updated, out var recalc).Should().BeTrue();
        recalc.Should().NotBeNull();
        ApplyRecalc(c, recalc!);
    }

    /// <summary>Textes AFFICHÉS de toutes les lignes, comme la fenêtre les compose.</summary>
    private static List<string> FormatAll(SceneViewCoordinator c)
    {
        var scene = c.Scene!;
        var known = scene.Speakers
            .Concat(scene.SelectedParticipants)
            .Concat(c.Rows.Where(r => r.Speaker is not null).Select(r => r.Speaker!));
        var replacer = new AliasReplacer(scene, known, includeWorld: false);
        return c.Rows
            .Select(r => SceneRowText.Format(scene, r, replacer).Text)
            .ToList();
    }

    [Fact]
    public void AliasPose_LeVraiNomNApparaitPlusDansAucuneLigne()
    {
        var c = LoadCoordinator(Fixture(), FixtureEntries());

        ApplyAlias(c, AriaR.Key, "Ysolde");

        var texts = FormatAll(c);
        texts.Should().NotBeEmpty();
        texts.Should().OnlyContain(t => !t.Contains("Aria Volte", StringComparison.Ordinal),
            "aucune ligne affichée ne doit contenir le vrai nom une fois l'alias posé");
        texts.Should().Contain(t => t.Contains("Ysolde", StringComparison.Ordinal));
        // L'emote sans espace de tête garde son espace (retouche 1), de bout en bout.
        texts.Should().Contain("Ysolde pose sa lanterne");
        // La ligne masquée est elle aussi aliasée.
        texts.Should().Contain(t => t.StartsWith("Ysolde : une confidence", StringComparison.Ordinal));
    }

    [Fact]
    public void AliasRetire_LeVraiNomRevientPartout()
    {
        var c = LoadCoordinator(Fixture(), FixtureEntries());
        ApplyAlias(c, AriaR.Key, "Ysolde");

        ApplyAlias(c, AriaR.Key, null);

        var texts = FormatAll(c);
        texts.Should().Contain("Aria Volte : Bonjour tout le monde !");
        texts.Should().Contain("Aria Volte pose sa lanterne");
        texts.Should().Contain(t => t.StartsWith("Aria Volte — Vous affichez un sourire vicieux.", StringComparison.Ordinal));
        texts.Should().Contain(t => t.StartsWith("Aria Volte : une confidence", StringComparison.Ordinal));
    }

    [Fact]
    public void AliasSurUnSeulHomonyme_LAutreGardeSonNom()
    {
        var c = LoadCoordinator(Fixture(withHomonymLine: true), FixtureEntries(withHomonymLine: true));

        ApplyAlias(c, AriaR.Key, "Ysolde");

        var texts = FormatAll(c);
        // Les lignes d'Aria@Ragnarok portent l'alias...
        texts.Should().Contain("Ysolde : Bonjour tout le monde !");
        // ...mais l'autre homonyme garde SON nom, y compris dans son texte (règle
        // AliasReplacer : le locuteur homonyme sans alias garde son nom).
        texts.Should().Contain("Aria Volte sourit.");
        texts.Should().NotContain(t => t.StartsWith("Ysolde", StringComparison.Ordinal) && t.Contains("sourit", StringComparison.Ordinal));
    }
}
