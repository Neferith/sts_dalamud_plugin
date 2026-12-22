using FluentAssertions;
using Newtonsoft.Json;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests;

public sealed class ConfigurationTests
{
    // Comme Dalamud : Newtonsoft avec TypeNameHandling.Objects et ObjectCreationHandling.Auto (défaut).
    private static readonly JsonSerializerSettings NewtonsoftSettings = new()
    {
        TypeNameHandling = TypeNameHandling.Objects,
    };

    [Fact]
    public void DefaultChannels_MatchPlanSection3()
    {
        SceneSettings.DefaultEnabledChannels().Should().BeEquivalentTo(new[]
        {
            SceneChannel.Say,
            SceneChannel.Emote,
            SceneChannel.StandardEmote,
            SceneChannel.Yell,
            SceneChannel.Party,
            SceneChannel.Random,
        });
    }

    [Fact]
    public void UncheckedChannel_StaysUncheckedAfterReload_NewtonsoftLikeDalamud()
    {
        var settings = new SceneSettings();
        // L'utilisateur décoche « Yell » et « Random » : on matérialise la liste sauvegardée sans eux.
        var saved = settings.GetEnabledChannels();
        saved.Remove(SceneChannel.Yell);
        saved.Remove(SceneChannel.Random);
        settings.EnabledChannels = saved;

        var json = JsonConvert.SerializeObject(settings, NewtonsoftSettings);
        var reloaded = JsonConvert.DeserializeObject<SceneSettings>(json, NewtonsoftSettings);

        reloaded.Should().NotBeNull();
        reloaded!.GetEnabledChannels().Should().NotContain(SceneChannel.Yell);
        reloaded.GetEnabledChannels().Should().NotContain(SceneChannel.Random);
        reloaded.GetEnabledChannels().Should().Contain(SceneChannel.Say);
    }

    [Fact]
    public void NeverConfigured_NullChannelList_FallsBackToDefaults()
    {
        var settings = new SceneSettings();
        settings.EnabledChannels.Should().BeNull();

        var reloaded = JsonConvert.DeserializeObject<SceneSettings>("{}", NewtonsoftSettings);

        reloaded.Should().NotBeNull();
        reloaded!.EnabledChannels.Should().BeNull();
        reloaded.GetEnabledChannels().Should().BeEquivalentTo(SceneSettings.DefaultEnabledChannels());
    }

    [Fact]
    public void EmptySavedList_StaysEmpty_NotReplacedByDefaults()
    {
        var settings = new SceneSettings { EnabledChannels = new HashSet<SceneChannel>() };

        var json = JsonConvert.SerializeObject(settings, NewtonsoftSettings);
        var reloaded = JsonConvert.DeserializeObject<SceneSettings>(json, NewtonsoftSettings);

        reloaded.Should().NotBeNull();
        reloaded!.GetEnabledChannels().Should().BeEmpty();
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(25, 25)]
    [InlineData(60, 60)]
    [InlineData(120, 60)]
    public void BufferMinutes_ClampedBetween0And60(int saved, int expected)
    {
        var settings = new SceneSettings { BufferMinutes = saved };

        settings.GetClampedBufferMinutes().Should().Be(expected);
    }

    [Fact]
    public void BufferMinutes_RoundTrips()
    {
        var settings = new SceneSettings { BufferMinutes = 25 };

        var json = JsonConvert.SerializeObject(settings, NewtonsoftSettings);
        var reloaded = JsonConvert.DeserializeObject<SceneSettings>(json, NewtonsoftSettings);

        reloaded!.BufferMinutes.Should().Be(25);
    }
}
