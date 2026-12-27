using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests du résultat de jet et de la session du moteur STS.</summary>
public class StsEngineRollResultAndSessionTests
{
    private static StsEngine Engine() => StsEngine.CreateDefault();

    /// <summary>Vérifie que le moteur expose le total du rang et des seuls traits permanents.</summary>
    [Fact]
    public void RerollsTotal_UtiliseLeRangEtLesTraitsPermanents()
    {
        var engine = Engine();
        engine.ChangeRank(RankKey.Veteran);
        engine.SetEquippedTraits(
        [
            new Trait("permanent", "Permanent", "desc", TraitCategory.Connaissance,
                Effects: [new TraitEffect(TraitEffectType.BonusRerolls, Value: 1)]),
            new Trait("contextuel", "Contextuel", "desc", TraitCategory.Connaissance,
                Effects: [new TraitEffect(TraitEffectType.BonusRerolls, Value: 4, Context: "combat")])
        ]);

        engine.RerollsTotal.Should().Be(3);
    }

    /// <summary>Vérifie que le palier de base ignore le palier forcé.</summary>
    [Fact]
    public void BasePalier_AvecPalierOverride_ResteCalculeDepuisLeRangEtLeModificateur()
    {
        var engine = Engine();
        engine.ChangeRank(RankKey.Mentor);
        engine.Modifier = 1;
        engine.PalierOverride = 8;

        engine.BasePalier.Should().Be(3);
        engine.EffectivePalier.Should().Be(8);
    }

    /// <summary>Vérifie que le résultat conserve le mode choisi, en interne et en /random.</summary>
    [Theory]
    [InlineData(false, RollMode.Normal)]
    [InlineData(false, RollMode.Avantage)]
    [InlineData(false, RollMode.Desavantage)]
    [InlineData(true, RollMode.Normal)]
    [InlineData(true, RollMode.Avantage)]
    [InlineData(true, RollMode.Desavantage)]
    public void RollResult_ModeInterneEtRandom_RefleteLeModeChoisi(bool gameRandom, RollMode mode)
    {
        var engine = Engine();
        engine.Mode = mode;

        if (gameRandom)
        {
            engine.BeginRoll();
            engine.ReceiveRandom(123);
            engine.ReceiveRandom(123); // second set, sans effet en mode normal
        }
        else
        {
            engine.Roll();
        }

        engine.LastResult!.Mode.Should().Be(mode);
    }

    /// <summary>Vérifie que le résultat conserve le mode imposé par un trait, en interne et en /random.</summary>
    [Theory]
    [InlineData(false, RollMode.Normal, RollMode.Avantage)]
    [InlineData(true, RollMode.Normal, RollMode.Avantage)]
    [InlineData(false, RollMode.Desavantage, RollMode.Desavantage)]
    [InlineData(true, RollMode.Desavantage, RollMode.Desavantage)]
    public void RollResult_ModeInterneEtRandom_RefleteLeModeImposeParUnTrait(
        bool gameRandom,
        RollMode selectedMode,
        RollMode forcedMode)
    {
        var engine = Engine();
        engine.Mode = selectedMode;
        engine.SetEquippedTraits(
        [
            new Trait("force", "Force", "desc", TraitCategory.Job,
                Effects: [new TraitEffect(TraitEffectType.ForceRollMode, ForcedMode: forcedMode)])
        ]);

        if (gameRandom)
        {
            engine.BeginRoll();
            engine.ReceiveRandom(123);
            engine.ReceiveRandom(123); // second set, sans effet en mode normal
        }
        else
        {
            engine.Roll();
        }

        engine.LastResult!.Mode.Should().Be(forcedMode);
    }

    /// <summary>Vérifie que l'annulation sans attente conserve tout l'état de la session.</summary>
    [Fact]
    public void CancelPendingRoll_SansAttente_NeChangeRien()
    {
        var engine = Engine();
        engine.Roll();
        var previousResult = engine.LastResult;
        var rerollsLeft = engine.RerollsLeft;
        var historyCount = engine.History.Count;
        engine.PalierOverride = 8;

        engine.CancelPendingRoll();

        engine.State.Should().Be(EngineState.Idle);
        engine.LastResult.Should().BeSameAs(previousResult);
        engine.RerollsLeft.Should().Be(rerollsLeft);
        engine.PalierOverride.Should().Be(8);
        engine.History.Should().HaveCount(historyCount);
    }

    /// <summary>Vérifie qu'un jet en attente est annulé sans produire de résultat.</summary>
    [Fact]
    public void CancelPendingRoll_PendantUnJet_RetourneIdleEtEffaceLesDonneesEnAttente()
    {
        var engine = Engine();
        engine.BeginRoll();
        engine.PalierOverride = 8;

        engine.CancelPendingRoll();

        engine.State.Should().Be(EngineState.Idle);
        engine.HasRolled.Should().BeFalse();
        engine.LastResult.Should().BeNull();
        engine.PalierOverride.Should().BeNull();
        engine.ReceiveRandom(123).Should().BeFalse();
        engine.RerollsLeft.Should().Be(engine.RerollsTotal);
        engine.History.Should().BeEmpty();
    }

    /// <summary>Vérifie qu'un reroll annulé est rendu avec son palier forcé et que le résultat précédent est conservé.</summary>
    [Fact]
    public void CancelPendingRoll_PendantUnReroll_RendLeRerollEtConserveLeResultatPrecedent()
    {
        var engine = Engine();
        engine.ChangeRank(RankKey.Veteran);
        engine.BeginRoll();
        engine.ReceiveRandom(123);
        var previousResult = engine.LastResult;
        var historyCount = engine.History.Count;
        var rerollsBefore = engine.RerollsLeft;
        engine.BeginReroll().Should().BeTrue();
        engine.RerollsLeft.Should().Be(rerollsBefore - 1);
        engine.PalierOverride = 8;

        engine.CancelPendingRoll();

        engine.RerollsLeft.Should().Be(rerollsBefore);
        engine.LastResult.Should().BeSameAs(previousResult);
        engine.State.Should().Be(EngineState.Idle);
        engine.PalierOverride.Should().Be(8);
        engine.ReceiveRandom(456).Should().BeFalse();
        engine.History.Should().HaveCount(historyCount);

        engine.BeginReroll().Should().BeTrue();
        engine.ReceiveRandom(456).Should().BeTrue();
        engine.LastResult!.Palier.Should().Be(8);
    }
}
