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

    // ---------------------------------------------------------------- Lot 5.2 : canaux et rappel

    [Fact]
    public void WithChannel_NullList_MaterializesDefaultsThenToggles()
    {
        var settings = new SceneSettings(); // EnabledChannels null = jamais réglé

        var updated = settings.WithChannel(SceneChannel.Yell, enabled: false);

        updated.Should().NotContain(SceneChannel.Yell);
        updated.Should().Contain(SceneChannel.Say); // les autres défauts sont conservés
        settings.EnabledChannels.Should().BeNull("WithChannel ne modifie pas l'original en place");
    }

    [Fact]
    public void WithChannel_NeverMutatesTheReturnedListInPlace()
    {
        var settings = new SceneSettings();
        var before = settings.GetEnabledChannels();

        var updated = settings.WithChannel(SceneChannel.Party, enabled: false);

        before.Should().Contain(SceneChannel.Party, "la liste lue par la capture ne doit pas être modifiée en place");
        updated.Should().NotContain(SceneChannel.Party);
        updated.Should().NotBeSameAs(before);
    }

    [Fact]
    public void WithChannel_EmptySavedList_StaysMinimal()
    {
        var settings = new SceneSettings { EnabledChannels = new HashSet<SceneChannel>() };

        var updated = settings.WithChannel(SceneChannel.Say, enabled: true);

        updated.Should().ContainSingle().Which.Should().Be(SceneChannel.Say);
    }

    [Fact]
    public void WithChannel_TogglingOnAddsTheChannel()
    {
        var settings = new SceneSettings { EnabledChannels = new HashSet<SceneChannel> { SceneChannel.Say } };

        var updated = settings.WithChannel(SceneChannel.TellIncoming, enabled: true);

        updated.Should().BeEquivalentTo(new[] { SceneChannel.Say, SceneChannel.TellIncoming });
    }

    [Fact]
    public void ReminderSeen_DefaultsToFalse_AndRoundTrips()
    {
        var settings = new SceneSettings();
        settings.ReminderSeen.Should().BeFalse();

        settings.ReminderSeen = true;
        var json = JsonConvert.SerializeObject(settings, NewtonsoftSettings);
        var reloaded = JsonConvert.DeserializeObject<SceneSettings>(json, NewtonsoftSettings);

        reloaded!.ReminderSeen.Should().BeTrue();
    }

    [Fact]
    public void ReminderSeen_AbsentFromOldConfig_ReloadsAsFalse()
    {
        var reloaded = JsonConvert.DeserializeObject<SceneSettings>("{}", NewtonsoftSettings);

        reloaded!.ReminderSeen.Should().BeFalse();
    }
}
