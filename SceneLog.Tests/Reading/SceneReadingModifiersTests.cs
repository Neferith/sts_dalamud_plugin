using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.UseCases;
using Xunit;

namespace SceneLog.Tests.Reading;

/// <summary>
/// Tests des modificateurs purs de la vue lecture (lot 6.2) : choix manuels (y compris
/// sur ligne recollée), alias, exclusions, garde-fou de scène active.
/// </summary>
public sealed class SceneReadingModifiersTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");
    private static readonly Speaker Bob = new("Bob", "MondeB");

    private static SceneEntry E(int id, string text, Speaker? speaker = null, SceneChannel channel = SceneChannel.Say)
        => new(id, T0.AddSeconds(id * 10), channel, null, speaker, text);

    // ---------------------------------------------------------------- Choix manuels

    [Fact]
    public void SetOverride_RejoinedLine_AppliesToAllSourceIds_ThenAutoRestores()
    {
        // Ligne recollée [1,2] : le choix s'applique aux DEUX SourceIds.
        var scene = new Scene();
        var entries = new[] { E(1, "(1/2) pomme", Alice), E(2, "(2/2) poire", Alice) };

        var cleaned = SceneCleaner.Clean(scene, entries);
        cleaned.Lines.Should().ContainSingle().Which.SourceIds.Should().Equal(1, 2);

        SceneReadingModifiers.SetOverride(scene, [1, 2], EntryOverride.Hide);
        var hidden = SceneCleaner.Clean(scene, entries);
        hidden.Lines.Should().BeEmpty();
        hidden.Hidden.Select(h => h.Id).Should().Equal(1, 2);
        hidden.Hidden.Should().OnlyContain(h => h.Reason == HiddenReason.Manual);

        // Retour au choix automatique : la ligne recollée réapparaît.
        SceneReadingModifiers.RemoveOverrides(scene, [1, 2]);
        var restored = SceneCleaner.Clean(scene, entries);
        restored.Lines.Should().ContainSingle().Which.SourceIds.Should().Equal(1, 2);
        restored.Hidden.Should().BeEmpty();
    }

    [Fact]
    public void SetOverride_Show_ForcesVisibleLine()
    {
        var scene = new Scene { ExcludedSpeakers = ["Bob@MondeB"] };
        var entries = new[] { E(1, "caché", Bob) };

        SceneReadingModifiers.SetOverride(scene, [1], EntryOverride.Show);

        var cleaned = SceneCleaner.Clean(scene, entries);
        cleaned.Lines.Should().ContainSingle();
        cleaned.Hidden.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- Alias

    [Fact]
    public void SetAlias_EmptyOrWhite_RemovesAlias()
    {
        var scene = new Scene { Aliases = { ["Bob@MondeB"] = "Bobby" } };

        SceneReadingModifiers.SetAlias(scene, "Bob@MondeB", "   ");
        scene.Aliases.Should().NotContainKey("Bob@MondeB");

        SceneReadingModifiers.SetAlias(scene, "Bob@MondeB", "Bobby");
        SceneReadingModifiers.SetAlias(scene, "Bob@MondeB", "");
        scene.Aliases.Should().NotContainKey("Bob@MondeB");
    }

    [Fact]
    public void SetAlias_SetsAliasOnSpeakerKey()
    {
        var scene = new Scene();

        SceneReadingModifiers.SetAlias(scene, "Bob@MondeB", "Bobby");

        scene.Aliases["Bob@MondeB"].Should().Be("Bobby");
        DisplayNameResolver.Resolve(scene, Bob).Should().Be("Bobby");
    }

    // ---------------------------------------------------------------- Exclusions et nettoyage

    [Fact]
    public void SetExcludedSpeaker_AddsAndRemoves()
    {
        var scene = new Scene();

        SceneReadingModifiers.SetExcludedSpeaker(scene, "Bob@MondeB", excluded: true);
        scene.ExcludedSpeakers.Should().Contain("Bob@MondeB");

        SceneReadingModifiers.SetExcludedSpeaker(scene, "Bob@MondeB", excluded: false);
        scene.ExcludedSpeakers.Should().NotContain("Bob@MondeB");
    }

    [Fact]
    public void SetExcludedChannel_AddsAndRemoves()
    {
        var scene = new Scene();

        SceneReadingModifiers.SetExcludedChannel(scene, SceneChannel.Party, excluded: true);
        scene.ExcludedChannels.Should().Contain(SceneChannel.Party);

        SceneReadingModifiers.SetExcludedChannel(scene, SceneChannel.Party, excluded: false);
        scene.ExcludedChannels.Should().NotContain(SceneChannel.Party);
    }

    [Fact]
    public void SetCleaningFlags_UpdateSceneCleaning()
    {
        var scene = new Scene();

        SceneReadingModifiers.SetKeepRolls(scene, keep: false);
        SceneReadingModifiers.SetCleanSimpleParentheses(scene, clean: false);

        scene.Cleaning.KeepRolls.Should().BeFalse();
        scene.Cleaning.CleanSimpleParentheses.Should().BeFalse();
    }

    // ---------------------------------------------------------------- Garde-fou scène active

    [Fact]
    public void EnsureActiveScene_MatchingActiveScene_Passes()
    {
        var id = Guid.NewGuid();
        var scene = new Scene { Id = id, Status = SceneStatus.Recording };

        var act = () => SceneReadingModifiers.EnsureActiveScene(scene, id);

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureActiveScene_FinishedScene_ThrowsRefused()
    {
        var id = Guid.NewGuid();
        var scene = new Scene { Id = id, Status = SceneStatus.Finished };

        var act = () => SceneReadingModifiers.EnsureActiveScene(scene, id);

        act.Should().Throw<SceneRefusedException>();
    }

    [Fact]
    public void EnsureActiveScene_OtherSceneId_ThrowsRefused()
    {
        var scene = new Scene { Id = Guid.NewGuid(), Status = SceneStatus.Recording };

        var act = () => SceneReadingModifiers.EnsureActiveScene(scene, Guid.NewGuid());

        act.Should().Throw<SceneRefusedException>();
    }
}
