using FluentAssertions;
using STSPlugin.Presentation;
using System;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du délai de réponse au /random.</summary>
public sealed class RollTimeoutTests
{
    /// <summary>Vérifie qu'un jet n'expire pas avant cinq secondes.</summary>
    [Fact]
    public void TryExpire_AvantCinqSecondes_NExpirePas()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);

        time.Advance(TimeSpan.FromSeconds(5) - TimeSpan.FromTicks(1));

        timeout.TryExpire().Should().BeFalse();
    }

    /// <summary>Vérifie qu'un jet expire exactement à cinq secondes et conserve le drapeau.</summary>
    [Fact]
    public void TryExpire_AExactementCinqSecondes_ExpireEtRetientLeDrapeau()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);

        time.Advance(TimeSpan.FromSeconds(5));

        timeout.TryExpire().Should().BeTrue();
        timeout.HasNoResponse.Should().BeTrue();
        timeout.TryExpire().Should().BeFalse();
    }

    /// <summary>Vérifie qu'un jet expire aussi après cinq secondes.</summary>
    [Fact]
    public void TryExpire_ApresCinqSecondes_Expire()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);

        time.Advance(TimeSpan.FromSeconds(6));

        timeout.TryExpire().Should().BeTrue();
        timeout.HasNoResponse.Should().BeTrue();
    }

    /// <summary>Vérifie que le délai repart au second /random d'un jet avec avantage.</summary>
    [Fact]
    public void Restart_AuSecondRandom_RepartPourCinqSecondes()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Reroll);
        time.Advance(TimeSpan.FromSeconds(4));

        timeout.Restart();
        time.Advance(TimeSpan.FromSeconds(4));
        timeout.TryExpire().Should().BeFalse();

        time.Advance(TimeSpan.FromSeconds(1));
        timeout.TryExpire().Should().BeTrue();
        timeout.IsRerollBlocked.Should().BeFalse("le type de jet est gardé");
    }

    /// <summary>Vérifie qu'un délai arrêté ne repart pas.</summary>
    [Fact]
    public void Restart_SansAttente_NeFaitRien()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);

        timeout.Restart();
        time.Advance(TimeSpan.FromSeconds(6));

        timeout.TryExpire().Should().BeFalse();
    }

    /// <summary>Vérifie qu'un résultat arrête le délai et qu'un jet suivant le redémarre.</summary>
    [Fact]
    public void Complete_PuisStart_ArretePuisRedemarreLeDelai()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);
        timeout.Complete();

        time.Advance(TimeSpan.FromSeconds(5));

        timeout.TryExpire().Should().BeFalse();
        timeout.HasNoResponse.Should().BeFalse();

        timeout.Start(RollTimeoutKind.Reroll);
        time.Advance(TimeSpan.FromSeconds(5));

        timeout.TryExpire().Should().BeTrue();
        timeout.HasNoResponse.Should().BeTrue();
    }

    /// <summary>Vérifie qu'un jet initial expiré bloque le reroll.</summary>
    [Fact]
    public void ExpirationJetInitial_BloqueReroll()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);
        time.Advance(TimeSpan.FromSeconds(5));

        timeout.TryExpire().Should().BeTrue();

        timeout.HasNoResponse.Should().BeTrue();
        timeout.IsRerollBlocked.Should().BeTrue();
    }

    /// <summary>Vérifie qu'un reroll expiré reste relançable.</summary>
    [Fact]
    public void ExpirationReroll_NBloquePasReroll()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Reroll);
        time.Advance(TimeSpan.FromSeconds(5));

        timeout.TryExpire().Should().BeTrue();

        timeout.HasNoResponse.Should().BeTrue();
        timeout.IsRerollBlocked.Should().BeFalse();
    }

    /// <summary>Vérifie qu'un résultat lève le blocage du reroll.</summary>
    [Fact]
    public void Complete_ApresExpiration_DebloqueReroll()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);
        time.Advance(TimeSpan.FromSeconds(5));
        timeout.TryExpire();

        timeout.Complete();

        timeout.HasNoResponse.Should().BeFalse();
        timeout.IsRerollBlocked.Should().BeFalse();
    }

    /// <summary>Vérifie qu'un nouvel event lève le blocage du reroll.</summary>
    [Fact]
    public void Reset_ApresExpiration_DebloqueReroll()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);
        time.Advance(TimeSpan.FromSeconds(5));
        timeout.TryExpire();

        timeout.Reset();

        timeout.HasNoResponse.Should().BeFalse();
        timeout.IsRerollBlocked.Should().BeFalse();
        timeout.TryExpire().Should().BeFalse();
    }

    /// <summary>Vérifie que le jet suivant efface le drapeau de non-réponse.</summary>
    [Fact]
    public void Start_ApresExpiration_EffaceLeDrapeau()
    {
        var time = new FakeTimeProvider();
        var timeout = new RollTimeout(time);
        timeout.Start(RollTimeoutKind.Roll);
        time.Advance(TimeSpan.FromSeconds(5));
        timeout.TryExpire();

        timeout.Start(RollTimeoutKind.Roll);

        timeout.HasNoResponse.Should().BeFalse();
        timeout.IsRerollBlocked.Should().BeFalse();
        timeout.TryExpire().Should().BeFalse();
    }

    internal sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delay) => _utcNow += delay;
    }
}
