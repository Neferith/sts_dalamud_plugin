using System;
using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de la pause entre deux /random.</summary>
public sealed class RandomCooldownTests
{
    /// <summary>La pause dure une seconde après chaque /random, et chacun la fait repartir.</summary>
    [Fact]
    public void IsActive_UneSecondeApresChaqueRandom()
    {
        var time = new RollTimeoutTests.FakeTimeProvider();
        var cooldown = new RandomCooldown(time);
        cooldown.IsActive.Should().BeFalse("rien n'a encore été lancé");

        cooldown.Restart();
        time.Advance(TimeSpan.FromSeconds(0.9));
        cooldown.IsActive.Should().BeTrue();

        cooldown.Restart();
        time.Advance(TimeSpan.FromSeconds(0.9));
        cooldown.IsActive.Should().BeTrue();
        time.Advance(TimeSpan.FromSeconds(0.1));
        cooldown.IsActive.Should().BeFalse();
    }
}
