using FluentAssertions;
using Sts.Domain;
using STSPlugin.Presentation;
using System;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de la décision de remise à zéro de la session.</summary>
public sealed class SessionResetGuardTests
{
    /// <summary>Le premier personnage rencontré impose une remise à zéro.</summary>
    [Fact]
    public void ShouldReset_PremierAppel_RetourneTrue()
    {
        var guard = new SessionResetGuard();

        var result = guard.ShouldReset(Guid.NewGuid(), RankKey.Novice, Rank.Get(RankKey.Novice));

        result.Should().BeTrue();
    }

    /// <summary>Le même personnage avec le même rang conserve la session.</summary>
    [Fact]
    public void ShouldReset_MemePersonnageEtRang_RetourneFalse()
    {
        var guard = new SessionResetGuard();
        var characterId = Guid.NewGuid();
        guard.ShouldReset(characterId, RankKey.Novice, Rank.Get(RankKey.Novice));

        var result = guard.ShouldReset(characterId, RankKey.Novice, Rank.Get(RankKey.Novice));

        result.Should().BeFalse();
    }

    /// <summary>Un changement de rang impose une remise à zéro.</summary>
    [Fact]
    public void ShouldReset_RangChange_RetourneTrue()
    {
        var guard = new SessionResetGuard();
        var characterId = Guid.NewGuid();
        guard.ShouldReset(characterId, RankKey.Novice, Rank.Get(RankKey.Novice));

        var result = guard.ShouldReset(characterId, RankKey.Veteran, Rank.Get(RankKey.Veteran));

        result.Should().BeTrue();
    }

    /// <summary>Un autre personnage au même rang impose une remise à zéro.</summary>
    [Fact]
    public void ShouldReset_AutrePersonnageMemeRang_RetourneTrue()
    {
        var guard = new SessionResetGuard();
        guard.ShouldReset(Guid.NewGuid(), RankKey.Novice, Rank.Get(RankKey.Novice));
        var otherId = Guid.NewGuid();

        var result = guard.ShouldReset(otherId, RankKey.Novice, Rank.Get(RankKey.Novice));

        result.Should().BeTrue();
        guard.ShouldReset(otherId, RankKey.Novice, Rank.Get(RankKey.Novice)).Should().BeFalse();
    }

    /// <summary>Un rang moteur différent de la fiche impose une remise à zéro.</summary>
    [Fact]
    public void ShouldReset_MemeFicheMaisRangMoteurDifferent_RetourneTrue()
    {
        var guard = new SessionResetGuard();
        var characterId = Guid.NewGuid();
        guard.ShouldReset(characterId, RankKey.Novice, Rank.Get(RankKey.Novice));

        var result = guard.ShouldReset(characterId, RankKey.Novice, Rank.Get(RankKey.Veteran));

        result.Should().BeTrue();
    }
}
