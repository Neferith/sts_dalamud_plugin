using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>
/// Tests des groupes de canaux des réglages (lot 8.2) : tout canal de l'enum sauf
/// PlaceChange doit être dans UN groupe, une seule fois — un canal ajouté plus tard
/// à l'enum et absent des groupes fait échouer ces tests.
/// </summary>
public sealed class SettingsModelTests
{
    [Fact]
    public void ChannelGroups_TroisGroupes()
    {
        SettingsModel.ChannelGroups.Should().HaveCount(3);
    }

    [Fact]
    public void ChannelGroups_ToutCanalSaufPlaceChange_DansUnSeulGroupe()
    {
        var all = SettingsModel.ChannelGroups.SelectMany(g => g.Channels).ToList();
        var expected = Enum.GetValues<SceneChannel>().Where(c => c != SceneChannel.PlaceChange).ToList();

        all.Should().HaveCount(expected.Count);
        foreach (var channel in expected)
            all.Count(c => c.Channel == channel)
                .Should().Be(1, $"le canal {channel} doit apparaître dans un groupe, une seule fois");
    }

    [Fact]
    public void ChannelGroups_PlaceChange_NullePart()
    {
        SettingsModel.ChannelGroups.SelectMany(g => g.Channels)
            .Should().NotContain(c => c.Channel == SceneChannel.PlaceChange);
    }

    [Fact]
    public void ChannelGroups_TitresEtLibellesNonVides()
    {
        foreach (var group in SettingsModel.ChannelGroups)
        {
            group.Title.Should().NotBeNullOrWhiteSpace();
            group.Channels.Should().NotBeEmpty();
            foreach (var box in group.Channels)
                box.Label.Should().NotBeNullOrWhiteSpace();
        }
    }
}
