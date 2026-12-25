using System.Diagnostics;
using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Cleaning;

public sealed class SceneCleanerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static SceneEntry Entry(int id, string text, Speaker? speaker = null,
        SceneChannel channel = SceneChannel.Say, DateTimeOffset? at = null)
        => new(id, at ?? T0.AddSeconds(id * 10), channel, null, speaker, text);

    [Fact]
    public void EmptyScene_ReturnsEmpty()
    {
        var result = SceneCleaner.Clean(new Scene(), []);

        result.Lines.Should().BeEmpty();
        result.Hidden.Should().BeEmpty();
    }

    [Fact]
    public void ManualHide_MasksWithManualReason()
    {
        var scene = new Scene();
        scene.Overrides[1] = EntryOverride.Hide;

        var result = SceneCleaner.Clean(scene, [Entry(1, "Bonjour", Alice)]);

        result.Lines.Should().BeEmpty();
        result.Hidden.Should().ContainSingle().Which.Should().Be(new HiddenEntry(1, HiddenReason.Manual));
    }

    [Fact]
    public void ManualShow_OnHrpLine_KeepsRawText()
    {
        var scene = new Scene();
        scene.Overrides[1] = EntryOverride.Show;

        var result = SceneCleaner.Clean(scene, [Entry(1, "((je reviens))", Alice)]);

        result.Hidden.Should().BeEmpty();
        result.Lines.Should().ContainSingle().Which.Text.Should().Be("((je reviens))");
    }

    [Fact]
    public void ManualShow_CanStillBeRejoined()
    {
        var scene = new Scene();
        scene.Overrides[1] = EntryOverride.Show;

        var result = SceneCleaner.Clean(scene,
        [
            Entry(1, "(( début", Alice),
            Entry(2, "(2/2) fin", Alice),
        ]);

        // Une ligne « Show » participe au recollage si un indice existe, tout en gardant son texte brut.
        result.Lines.Should().HaveCount(2);
        result.Lines[0].Text.Should().Be("(( début");
    }

    [Fact]
    public void ExcludedSpeaker_MasksWithReason()
    {
        var scene = new Scene();
        scene.ExcludedSpeakers.Add(Bob.Key);

        var result = SceneCleaner.Clean(scene,
        [
            Entry(1, "Bonjour", Alice),
            Entry(2, "Bob parle", Bob),
        ]);

        result.Lines.Should().ContainSingle().Which.Text.Should().Be("Bonjour");
        result.Hidden.Should().ContainSingle().Which.Should().Be(new HiddenEntry(2, HiddenReason.ExcludedSpeaker));
    }

    [Fact]
    public void RollsDisabled_MasksJets()
    {
        var scene = new Scene { Cleaning = new CleaningOptions { KeepRolls = false } };

        var result = SceneCleaner.Clean(scene,
        [
            Entry(1, "Vous jetez les dés", Alice, SceneChannel.Random),
            Entry(2, "[STS] jet", Alice),
            Entry(3, "Bonjour", Alice),
        ]);

        result.Lines.Should().ContainSingle().Which.Text.Should().Be("Bonjour");
        result.Hidden.Select(h => h.Reason).Should().OnlyContain(r => r == HiddenReason.RollsDisabled);
        result.Hidden.Should().HaveCount(2);
    }

    [Fact]
    public void KeepRolls_Enabled_KeepsJetsVisible()
    {
        var scene = new Scene { Cleaning = new CleaningOptions { KeepRolls = true } };

        var result = SceneCleaner.Clean(scene, [Entry(1, "[STS] jet", Alice)]);

        result.Lines.Should().ContainSingle().Which.IsRoll.Should().BeTrue();
        result.Hidden.Should().BeEmpty();
    }


    [Fact]
    public void ExcludedChannel_MasksWithReason()
    {
        var scene = new Scene();
        scene.ExcludedChannels.Add(SceneChannel.Party);

        var result = SceneCleaner.Clean(scene,
        [
            Entry(1, "Bonjour", Alice),
            Entry(2, "Team speak", Alice, SceneChannel.Party),
        ]);

        result.Lines.Should().ContainSingle().Which.Text.Should().Be("Bonjour");
        result.Hidden.Should().ContainSingle().Which.Should().Be(new HiddenEntry(2, HiddenReason.ExcludedChannel));
    }

    [Fact]
    public void ManualShow_OnExcludedChannel_KeepsLine()
    {
        var scene = new Scene();
        scene.ExcludedChannels.Add(SceneChannel.Party);
        scene.Overrides[1] = EntryOverride.Show;

        var result = SceneCleaner.Clean(scene, [Entry(1, "Team speak", Alice, SceneChannel.Party)]);

        result.Hidden.Should().BeEmpty();
        result.Lines.Should().ContainSingle().Which.Text.Should().Be("Team speak");
    }


    [Fact]
    public void DisplayName_AliasWinsOverName()
    {
        var scene = new Scene();
        scene.Aliases[Alice.Key] = "Ali";

        var result = SceneCleaner.Clean(scene, [Entry(1, "Bonjour", Alice)]);

        result.Lines.Should().ContainSingle().Which.DisplayName.Should().Be("Ali");
    }

    [Fact]
    public void DisplayName_WithoutAlias_UsesName()
    {
        var result = SceneCleaner.Clean(new Scene(), [Entry(1, "Bonjour", Alice)]);

        result.Lines.Should().ContainSingle().Which.DisplayName.Should().Be("Alice");
    }

    [Fact]
    public void DisplayName_NullSpeaker_IsEmpty()
    {
        var result = SceneCleaner.Clean(new Scene(), [Entry(1, "Vous jetez les dés", null, SceneChannel.Random)]);

        result.Lines.Should().ContainSingle().Which.DisplayName.Should().BeEmpty();
    }


    [Fact]
    public void Lines_OrderedByFirstPartId_AndHiddenById()
    {
        var scene = new Scene();
        scene.Overrides[2] = EntryOverride.Hide;
        scene.Overrides[4] = EntryOverride.Hide;

        var result = SceneCleaner.Clean(scene,
        [
            Entry(1, "(1/2) un", Alice),
            Entry(2, "masqué", Alice),
            Entry(3, "(2/2) deux", Alice),
            Entry(4, "masqué aussi", Bob),
            Entry(5, "cinq", Alice),
        ]);

        result.Lines.Select(l => l.SourceIds[0]).Should().Equal(1, 5);
        result.Lines[0].SourceIds.Should().Equal(1, 3);
        result.Hidden.Select(h => h.Id).Should().Equal(2, 4);
    }

    [Fact]
    public void EveryEntry_AppearsExactlyOnce_InLinesOrHidden()
    {
        var scene = new Scene { Cleaning = new CleaningOptions { KeepRolls = false } };
        scene.Overrides[5] = EntryOverride.Hide;
        scene.Overrides[8] = EntryOverride.Show;
        scene.ExcludedSpeakers.Add(Bob.Key);

        var entries = new[]
        {
            Entry(1, "Bonjour", Alice),
            Entry(2, "(( brb ))", Alice),
            Entry(3, "Vous jetez les dés", Alice, SceneChannel.Random),
            Entry(4, "Bob parle", Bob),
            Entry(5, "masqué manuel", Alice),
            Entry(6, "(1/2) foo", Alice),
            Entry(7, "(2/2) bar", Alice),
            Entry(8, "(( visible ))", Alice),
            Entry(9, "oups ))", Alice),
        };

        var result = SceneCleaner.Clean(scene, entries);

        var lineIds = result.Lines.SelectMany(l => l.SourceIds).ToList();
        var hiddenIds = result.Hidden.Select(h => h.Id).ToList();
        var allIds = lineIds.Concat(hiddenIds).OrderBy(i => i).ToList();

        allIds.Should().Equal(1, 2, 3, 4, 5, 6, 7, 8, 9);
        lineIds.Should().OnlyHaveUniqueItems();
        hiddenIds.Should().OnlyHaveUniqueItems();
    }


    [Fact]
    public void Clean_IsPure_SameInputSameResult_AndDoesNotMutate()
    {
        var scene = new Scene();
        scene.Aliases[Alice.Key] = "Ali";
        var entries = new[]
        {
            Entry(1, "Elle sourit. ((brb))", Alice),
            Entry(2, "(1/2) foo", Alice),
            Entry(3, "(2/2) bar", Alice),
        };
        var originalTexts = entries.Select(e => e.Text).ToList();
        var originalCount = scene.EntryCount;

        var first = SceneCleaner.Clean(scene, entries);
        var second = SceneCleaner.Clean(scene, entries);

        second.Should().BeEquivalentTo(first);
        entries.Select(e => e.Text).Should().Equal(originalTexts);
        scene.EntryCount.Should().Be(originalCount);
        scene.Aliases.Should().ContainSingle();
    }


    [Fact]
    public void Rejoin_AfterSimpleParenthesesCleaning_KeepsRemainingText()
    {
        var result = SceneCleaner.Clean(new Scene(),
        [
            Entry(1, "(1/2) début", Alice),
            Entry(2, "(2/2) (brb) fin", Alice),
        ]);

        var line = result.Lines.Should().ContainSingle().Which;
        line.Text.Should().Be("début fin");
        line.IsShortened.Should().BeTrue("un des morceaux recollés a été raccourci");
    }

    [Fact]
    public void Rejoin_AfterSimpleParenthesesCleaning_DropsEmptyLastPart()
    {
        var result = SceneCleaner.Clean(new Scene(),
        [
            Entry(1, "(1/2) début", Alice),
            Entry(2, "(2/2) (brb)", Alice),
        ]);

        result.Lines.Should().ContainSingle().Which.Text.Should().Be("début");
    }


    [Fact]
    public void IsShortened_SimpleDoubleAndIntactLines_AreDistinct()
    {
        var result = SceneCleaner.Clean(new Scene(),
        [
            Entry(1, "Il (brb) sourit", Alice),
            Entry(2, "Elle ((brb)) sourit", Bob),
            Entry(3, "Bonjour", Alice),
        ]);

        result.Lines.Select(l => l.IsShortened).Should().Equal(true, true, false);
    }

    [Fact]
    public void IsShortened_ManualShow_RawLineIsNotShortened()
    {
        var scene = new Scene();
        scene.Overrides[1] = EntryOverride.Show;

        var result = SceneCleaner.Clean(scene,
            [Entry(1, "Il (brb) sourit", Alice)]);

        var line = result.Lines.Should().ContainSingle().Which;
        line.Text.Should().Be("Il (brb) sourit");
        line.IsShortened.Should().BeFalse();
    }


    [Fact]
    public void Clean_With5000EntriesFilledWithOpeningParentheses_StaysFast()
    {
        var entries = Enumerable.Range(1, 5000)
            .Select(i => Entry(i, new string('(', 500) + " texte " + i, Alice))
            .ToList();

        var stopwatch = Stopwatch.StartNew();
        var result = SceneCleaner.Clean(new Scene(), entries);
        stopwatch.Stop();

        // Cas pathologique : 500 « (( » sans fermeture, traités une seule fois chacun.
        var processed = result.Lines.Sum(l => l.SourceIds.Count) + result.Hidden.Count;
        processed.Should().Be(5000);
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5),
            "le nettoyage de 5 000 entrées pathologiques doit rester rapide (pas de backtracking)");
    }
}
