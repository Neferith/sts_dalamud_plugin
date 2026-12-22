using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using Xunit;

namespace SceneLog.Tests.Reading;

/// <summary>
/// Tests de la logique pure de la vue lecture (lot 6.1) : fusion disque + file,
/// construction des lignes (insertion des masquées selon l'Id), recherche normalisée,
/// résultat périmé.
/// </summary>
public sealed class SceneReadingTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static SceneEntry E(int id, string text, Speaker? speaker = null, SceneChannel channel = SceneChannel.Say)
        => new(id, T0.AddSeconds(id * 10), channel, null, speaker, text);

    // ---------------------------------------------------------------- Fusion disque + file

    [Fact]
    public void MergeEntries_DedupById_OrderedById()
    {
        var disk = new[] { E(1, "un"), E(2, "deux"), E(3, "trois") };
        // L'entrée 3 est écrite sur disque mais pas encore acquittée : elle est aussi dans la file.
        var pending = new[] { E(3, "trois"), E(4, "quatre") };

        var merged = SceneReading.MergeEntries(disk, pending);

        merged.Select(e => e.Id).Should().Equal(1, 2, 3, 4);
        merged.Select(e => e.Text).Should().Equal("un", "deux", "trois", "quatre");
    }

    [Fact]
    public void MergeEntries_PendingReadBeforeDisk_NoEntryLost()
    {
        // Scénario du plan : PeekPending lu AVANT le disque. L'entrée 4 a été écrite
        // entre les deux lectures : elle est dans les DEUX sources, et ne doit ni
        // disparaître ni être dupliquée.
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
        // Scène arrêtée : le disque a 1 et 2, la file contient encore 2 (écrite mais pas
        // acquittée) et 3 (pas encore écrite). La fusion ne perd rien et ne duplique rien.
        var disk = new[] { E(1, "un"), E(2, "deux") };
        var pending = new[] { E(2, "deux"), E(3, "trois") };

        var merged = SceneReading.MergeEntries(disk, pending);

        merged.Select(e => e.Id).Should().Equal(1, 2, 3);
    }

    // ---------------------------------------------------------------- Construction des lignes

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

        // Insérées à leur place selon l'Id, entre les lignes visibles.
        rows.Select(r => r.PositionId).Should().Equal(1, 2, 3, 5);
        var hidden = rows[1];
        hidden.IsHidden.Should().BeTrue();
        hidden.Reason.Should().Be(HiddenReason.ExcludedSpeaker);
        hidden.Text.Should().Be("texte brut"); // texte BRUT, pas nettoyé
        rows[2].Reason.Should().Be(HiddenReason.OutOfCharacter);
    }

    [Fact]
    public void BuildRows_HiddenRow_ShowsSpeakerName_AndAlias()
    {
        // Le nom du locuteur d'une ligne masquée est affiché (DisplayNameResolver),
        // avec l'alias s'il existe.
        var scene = new Scene { Aliases = { ["Bob@MondeB"] = "Bobby" } };
        var entries = new[] { E(1, "un", Alice), E(2, "caché", Bob) };
        var cleaned = new CleanedScene(
            Lines: [Line(1, "un", Alice)],
            Hidden: [new HiddenEntry(2, HiddenReason.Manual)]);

        var rows = SceneReading.BuildRows(scene, cleaned, entries, showHidden: true);

        rows[1].DisplayName.Should().Be("Bobby"); // alias

        var withoutAlias = SceneReading.BuildRows(new Scene(), cleaned, entries, showHidden: true);
        withoutAlias[1].DisplayName.Should().Be("Bob"); // nom sinon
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
        // Ligne recollée [1,4] et entrée masquée 2 : la masquée se positionne par son Id,
        // après la ligne dont le premier Id est 1.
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

    // ---------------------------------------------------------------- Recherche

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
        SceneReading.FilterRows(rows, "ALICE").Select(r => r.PositionId).Should().Equal(1); // nom affiché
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
        // Le nom (alias compris) d'une ligne masquée est pris en compte dans la recherche.
        var rows = new[]
        {
            new SceneDisplayRow(1, true, HiddenReason.Manual, T0, SceneChannel.Say, "Bobby", "texte brut", false),
            Row(2, "autre", "Alice"),
        };

        SceneReading.FilterRows(rows, "bobby").Select(r => r.PositionId).Should().Equal(1);
    }

    // ---------------------------------------------------------------- Résultat périmé

    [Fact]
    public void IsStaleResult_VersionMismatch_IsStale()
    {
        var id = Guid.NewGuid();
        SceneReading.IsStaleResult(resultVersion: 1, currentVersion: 2, resultSceneId: id, currentSceneId: id, isWindowOpen: true)
            .Should().BeTrue();
    }

    [Fact]
    public void IsStaleResult_OtherScene_IsStale()
    {
        SceneReading.IsStaleResult(resultVersion: 1, currentVersion: 1, resultSceneId: Guid.NewGuid(), currentSceneId: Guid.NewGuid(), isWindowOpen: true)
            .Should().BeTrue();
    }

    [Fact]
    public void IsStaleResult_WindowClosed_IsStale()
    {
        var id = Guid.NewGuid();
        SceneReading.IsStaleResult(resultVersion: 1, currentVersion: 1, resultSceneId: id, currentSceneId: id, isWindowOpen: false)
            .Should().BeTrue();
    }

    [Fact]
    public void IsStaleResult_CurrentAndOpen_IsNotStale()
    {
        var id = Guid.NewGuid();
        SceneReading.IsStaleResult(resultVersion: 3, currentVersion: 3, resultSceneId: id, currentSceneId: id, isWindowOpen: true)
            .Should().BeFalse();
    }

    // ---------------------------------------------------------------- Helpers

    private static SceneLine Line(int id, string text, Speaker speaker)
        => new([id], T0.AddSeconds(id * 10), SceneChannel.Say, speaker, speaker.Name, text, false);

    private static SceneDisplayRow Row(int id, string text, string displayName)
        => new(id, false, null, T0, SceneChannel.Say, displayName, text, false);
}
