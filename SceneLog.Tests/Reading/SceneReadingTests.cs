using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using Xunit;

namespace SceneLog.Tests.Reading;

/// <summary>Tests de fusion, de construction et de recherche des lignes de lecture.</summary>
public sealed class SceneReadingTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static SceneEntry E(int id, string text, Speaker? speaker = null, SceneChannel channel = SceneChannel.Say)
        => new(id, T0.AddSeconds(id * 10), channel, null, speaker, text);


    [Fact]
    public void MergeEntries_DedupById_OrderedById()
    {
        var disk = new[] { E(1, "un"), E(2, "deux"), E(3, "trois") };
        // Une entrée écrite sur disque mais non acquittée est aussi dans la file.
        var pending = new[] { E(3, "trois"), E(4, "quatre") };

        var merged = SceneReading.MergeEntries(disk, pending);

        merged.Select(e => e.Id).Should().Equal(1, 2, 3, 4);
        merged.Select(e => e.Text).Should().Equal("un", "deux", "trois", "quatre");
    }

    [Fact]
    public void MergeEntries_PendingReadBeforeDisk_NoEntryLost()
    {
        // Entre PeekPending et la lecture disque, une entrée peut être dans les deux sources sans être perdue ni dupliquée.
        var pending = new[] { E(4, "quatre") };
        var disk = new[] { E(1, "un"), E(2, "deux"), E(3, "trois"), E(4, "quatre") };

        var merged = SceneReading.MergeEntries(disk, pending);

        merged.Select(e => e.Id).Should().Equal(1, 2, 3, 4);
    }

    [Fact]
    public void MergeEntries_UnorderedInputs_ReturnsOrderedById()
    {
        var disk = new[] { E(3, "trois"), E(1, "un") };
        var pending = new[] { E(5, "cinq"), E(2, "deux") };

        var merged = SceneReading.MergeEntries(disk, pending);

        merged.Select(e => e.Id).Should().Equal(1, 2, 3, 5);
    }

    [Fact]
    public void MergeEntries_StoppedSceneWithPendingEntries_MergedWithoutDuplicates()
    {
        // À l'arrêt, la fusion déduplique les entrées communes au disque et à la file sans en perdre.
        var disk = new[] { E(1, "un"), E(2, "deux") };
        var pending = new[] { E(2, "deux"), E(3, "trois") };

        var merged = SceneReading.MergeEntries(disk, pending);

        merged.Select(e => e.Id).Should().Equal(1, 2, 3);
    }


    [Fact]
    public void BuildRows_WithoutShowHidden_VisibleLinesOnly()
    {
        var entries = new[] { E(1, "un", Alice), E(2, "caché", Bob), E(3, "trois", Alice) };
        var cleaned = new CleanedScene(
            Lines: [Line(1, "un", Alice), Line(3, "trois", Alice)],
            Hidden: [new HiddenEntry(2, HiddenReason.ExcludedSpeaker)]);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: false);

        rows.Should().HaveCount(2);
        rows.Should().OnlyContain(r => !r.IsHidden);
        rows.Select(r => r.PositionId).Should().Equal(1, 3);
    }

    [Fact]
    public void BuildRows_WithShowHidden_HiddenInsertedAtIdPosition()
    {
        var entries = new[] { E(1, "un", Alice), E(2, "texte brut", Bob), E(3, "hrp brut"), E(5, "cinq", Alice) };
        var cleaned = new CleanedScene(
            Lines: [Line(1, "un", Alice), Line(5, "cinq", Alice)],
            Hidden:
            [
                new HiddenEntry(2, HiddenReason.ExcludedSpeaker),
                new HiddenEntry(3, HiddenReason.OutOfCharacter),
            ]);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: true);

        rows.Select(r => r.PositionId).Should().Equal(1, 2, 3, 5);
        var hidden = rows[1];
        hidden.IsHidden.Should().BeTrue();
        hidden.Reason.Should().Be(HiddenReason.ExcludedSpeaker);
        hidden.Text.Should().Be("texte brut");
        rows[2].Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void BuildRows_HiddenRow_ShowsSpeakerName_AndAlias()
    {
        // Une ligne masquée conserve le nom du locuteur, alias compris.
        var scene = new Scene { Aliases = { ["Bob@MondeB"] = "Bobby" } };
        var entries = new[] { E(1, "un", Alice), E(2, "caché", Bob) };
        var cleaned = new CleanedScene(
            Lines: [Line(1, "un", Alice)],
            Hidden: [new HiddenEntry(2, HiddenReason.Manual)]);

        var rows = SceneReading.BuildRows(scene, cleaned, entries, showHidden: true);

        rows[1].DisplayName.Should().Be("Bobby");

        var withoutAlias = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: true);
        withoutAlias[1].DisplayName.Should().Be("Bob");
    }

    [Fact]
    public void BuildRows_HiddenRow_WithoutSpeaker_HasEmptyDisplayName()
    {
        var entries = new[] { E(1, "un", Alice), E(2, "anonyme") };
        var cleaned = new CleanedScene(
            Lines: [Line(1, "un", Alice)],
            Hidden: [new HiddenEntry(2, HiddenReason.Manual)]);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: true);

        rows[1].DisplayName.Should().BeEmpty();
    }

    [Fact]
    public void BuildRows_HiddenInsideRejoinedRange_PositionedById()
    {
        // Une entrée masquée est positionnée par son Id, y compris autour d'une ligne recollée.
        var entries = new[] { E(1, "un", Alice), E(2, "caché", Bob), E(4, "quatre", Alice) };
        var cleaned = new CleanedScene(
            Lines: [new SceneLine([1, 4], T0, SceneChannel.Say, Alice, "Alice", "un quatre", false)],
            Hidden: [new HiddenEntry(2, HiddenReason.Manual)]);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: true);

        rows.Select(r => r.PositionId).Should().Equal(1, 2);
        rows[0].IsHidden.Should().BeFalse();
        rows[1].IsHidden.Should().BeTrue();
    }

    [Fact]
    public void BuildRows_RejoinedLine_KeepsAllSourceIds()
    {
        // Le choix manuel d'une ligne recollée s'applique à tous ses SourceIds.
        var entries = new[] { E(1, "un", Alice), E(2, "deux", Alice) };
        var cleaned = new CleanedScene(
            Lines: [new SceneLine([1, 2], T0, SceneChannel.Say, Alice, "Alice", "un deux", false)],
            Hidden: []);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: false);

        rows.Should().ContainSingle();
        rows[0].SourceIds.Should().Equal(1, 2);
    }

    [Fact]
    public void BuildRows_HiddenRow_SourceIdsIsItsOwnId()
    {
        var entries = new[] { E(1, "un", Alice), E(2, "caché", Bob) };
        var cleaned = new CleanedScene(
            Lines: [Line(1, "un", Alice)],
            Hidden: [new HiddenEntry(2, HiddenReason.Manual)]);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: true);

        rows[1].SourceIds.Should().Equal(2);
    }

    [Fact]
    public void BuildRows_PlaceChangeLine_FlaggedAsSeparator()
    {
        var entries = new[] { E(1, "Ul'dah", channel: SceneChannel.PlaceChange), E(2, "bonjour", Alice) };
        var cleaned = new CleanedScene(
            Lines:
            [
                new SceneLine([1], T0, SceneChannel.PlaceChange, null, "", "Ul'dah", false),
                Line(2, "bonjour", Alice),
            ],
            Hidden: []);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: false);

        rows[0].IsPlaceChange.Should().BeTrue();
        rows[0].Text.Should().Be("Ul'dah");
        rows[1].IsPlaceChange.Should().BeFalse();
    }


    [Fact]
    public void BuildRows_VisibleLine_PropagatesIsShortened()
    {
        var entries = new[] { E(1, "Il (brb) sourit", Alice), E(2, "caché", Bob) };
        var cleaned = new CleanedScene(
            Lines:
            [
                new SceneLine([1], T0, SceneChannel.Say, Alice, "Alice", "Il sourit", false,
                    IsShortened: true),
            ],
            Hidden: [new HiddenEntry(2, HiddenReason.Manual)]);

        var rows = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: true);

        rows[0].IsShortened.Should().BeTrue();
        rows[1].IsShortened.Should().BeFalse("une ligne masquée affiche son texte brut");
    }


    [Fact]
    public void FilterRows_IgnoresCaseAndAccents()
    {
        var rows = new[]
        {
            Row(1, "L'été à l'aube", "Alice"),
            Row(2, "Bonjour", "Eleadrila"),
            Row(3, "Autre chose", "Bob"),
        };

        SceneReading.FilterRows(rows, "ETE").Select(r => r.PositionId).Should().Equal(1);
        SceneReading.FilterRows(rows, "eleadrila").Select(r => r.PositionId).Should().Equal(2);
        SceneReading.FilterRows(rows, "ALICE").Select(r => r.PositionId).Should().Equal(1);
    }

    [Fact]
    public void FilterRows_BlankQuery_ReturnsEverything()
    {
        var rows = new[] { Row(1, "un", "Alice"), Row(2, "deux", "Bob") };

        SceneReading.FilterRows(rows, "").Should().HaveCount(2);
        SceneReading.FilterRows(rows, "   ").Should().HaveCount(2);
        SceneReading.FilterRows(rows, null).Should().HaveCount(2);
    }

    [Fact]
    public void FilterRows_NoMatch_ReturnsEmpty()
    {
        var rows = new[] { Row(1, "un", "Alice") };

        SceneReading.FilterRows(rows, "zzz").Should().BeEmpty();
    }

    [Fact]
    public void FilterRows_HiddenRow_FoundByAlias()
    {
        // La recherche d'une ligne masquée inclut son nom et son alias.
        var rows = new[]
        {
            new SceneDisplayRow(1, true, HiddenReason.Manual, T0, SceneChannel.Say, "Bobby", "texte brut", false, [1], Bob),
            Row(2, "autre", "Alice"),
        };

        SceneReading.FilterRows(rows, "bobby").Select(r => r.PositionId).Should().Equal(1);
    }


    private static SceneLine Line(int id, string text, Speaker speaker)
        => new([id], T0.AddSeconds(id * 10), SceneChannel.Say, speaker, speaker.Name, text, false);

    private static SceneDisplayRow Row(int id, string text, string displayName)
        => new(id, false, null, T0, SceneChannel.Say, displayName, text, false, [id], null);
}
