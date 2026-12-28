using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;
using static Sts.Domain.RollMode;

namespace STS.Domain.Tests;

/// <summary>Tests de l'avantage et du désavantage en /random : les deux sets viennent du jeu.</summary>
public class GameRandomTwoSetsTests
{
    private readonly FakeDiceRoller _roller = new(new DiceSet([1, 1, 1]));
    private readonly StsEngine _engine;

    /// <summary>Crée un moteur au rang Aventurier, palier 6.</summary>
    public GameRandomTwoSetsTests() => _engine = StsEngine.CreateDefault(diceRoller: _roller);

    /// <summary>Le premier /random ne donne pas de résultat, le second choisit entre les deux.</summary>
    [Theory]
    [InlineData(Avantage, 123, 678, new[] { 6, 7, 8 }, new[] { 1, 2, 3 })]
    [InlineData(Avantage, 678, 123, new[] { 6, 7, 8 }, new[] { 1, 2, 3 })]
    [InlineData(Desavantage, 123, 678, new[] { 1, 2, 3 }, new[] { 6, 7, 8 })]
    [InlineData(Desavantage, 678, 123, new[] { 1, 2, 3 }, new[] { 6, 7, 8 })]
    public void DeuxValeurs_ChoisitEntreLesDeux(RollMode mode, int first, int second, int[] chosen, int[] rejected)
    {
        _engine.Mode = mode;
        _engine.BeginRoll();
        _engine.PendingFirstSet.Should().BeNull();

        _engine.ReceiveRandom(first).Should().BeTrue();
        _engine.State.Should().Be(EngineState.WaitingDice);
        _engine.PendingFirstSet.Should().BeEquivalentTo(StsEngine.ParseRandomToDiceSet(first));
        _engine.LastResult.Should().BeNull();
        _engine.History.Should().BeEmpty();

        _engine.ReceiveRandom(second).Should().BeTrue();
        _engine.State.Should().Be(EngineState.Idle);
        _engine.PendingFirstSet.Should().BeNull();
        _engine.LastResult!.Chosen.Values.Should().Equal(chosen);
        _engine.LastResult.Rejected!.Values.Should().Equal(rejected);
        _engine.LastResult.Mode.Should().Be(mode);
        _engine.History.Should().ContainSingle();
        _roller.Calls.Should().Be(0, "le plugin ne tire plus aucun dé en /random");
    }

    /// <summary>Un trait qui impose un mode demande aussi deux /random.</summary>
    [Fact]
    public void ModeImposeParUnTrait_DemandeDeuxValeurs()
    {
        _engine.SetEquippedTraits([Forcing(Avantage)]);
        _engine.BeginRoll();

        _engine.ReceiveRandom(123);
        _engine.State.Should().Be(EngineState.WaitingDice);
        _engine.ReceiveRandom(678);

        _engine.LastResult!.Chosen.Values.Should().Equal(6, 7, 8);
    }

    /// <summary>Le mode est décidé au lancement : le changer pendant l'attente ne vaut que pour le jet suivant.</summary>
    [Theory]
    [InlineData(Avantage, Normal, true)]
    [InlineData(Avantage, Desavantage, true)]
    [InlineData(Normal, Avantage, false)]
    public void ModeChangePendantLAttente_GardeCeluiDuLancement(RollMode launched, RollMode changed, bool twoSets)
    {
        _engine.Mode = launched;
        _engine.BeginRoll();
        _engine.Mode = changed;

        _engine.ReceiveRandom(123);
        if (twoSets)
        {
            _engine.Mode = Normal;
            _engine.ReceiveRandom(678);
        }

        _engine.State.Should().Be(EngineState.Idle);
        _engine.LastResult!.Mode.Should().Be(launched);
    }

    /// <summary>Le reroll lance un seul /random, comparé au set écarté.</summary>
    [Fact]
    public void Reroll_UneSeuleValeur_CompareeAuSetEcarte()
    {
        RollTwice(123, 678);

        _engine.BeginReroll().Should().BeTrue();
        _engine.ReceiveRandom(777).Should().BeTrue();

        _engine.State.Should().Be(EngineState.Idle);
        _engine.LastResult!.Chosen.Values.Should().Equal(7, 7, 7);
        _engine.LastResult.Rejected!.Values.Should().Equal(1, 2, 3);
        _roller.Calls.Should().Be(0);
    }

    /// <summary>Sans set écarté, le reroll avec avantage demande lui aussi deux /random.</summary>
    [Fact]
    public void Reroll_AvantageChoisiApresUnJetNormal_DemandeDeuxValeurs()
    {
        _engine.BeginRoll();
        _engine.ReceiveRandom(123);
        _engine.Mode = Avantage;

        _engine.BeginReroll();
        _engine.ReceiveRandom(111).Should().BeTrue();
        _engine.State.Should().Be(EngineState.WaitingDice);
        _engine.ReceiveRandom(678).Should().BeTrue();

        _engine.LastResult!.Chosen.Values.Should().Equal(6, 7, 8);
        _engine.RerollsLeft.Should().Be(0);
        _roller.Calls.Should().Be(0);
    }

    /// <summary>Sans réponse au second /random, tout le jet est annulé et le suivant repart de zéro.</summary>
    [Fact]
    public void AnnulationAuSecond_OublieLePremier()
    {
        _engine.Mode = Avantage;
        _engine.BeginRoll();
        _engine.ReceiveRandom(999);

        _engine.CancelPendingRoll();

        _engine.State.Should().Be(EngineState.Idle);
        _engine.PendingFirstSet.Should().BeNull();
        _engine.LastResult.Should().BeNull();
        _engine.ReceiveRandom(678).Should().BeFalse();

        RollTwice(123, 234);
        _engine.LastResult!.Chosen.Values.Should().Equal(2, 3, 4);
    }

    /// <summary>Un reroll annulé à son second /random est rendu.</summary>
    [Fact]
    public void AnnulationDuRerollAuSecond_RendLeReroll()
    {
        _engine.BeginRoll();
        _engine.ReceiveRandom(123);
        var previous = _engine.LastResult;
        _engine.Mode = Avantage;
        _engine.BeginReroll();
        _engine.ReceiveRandom(999);

        _engine.CancelPendingRoll();

        _engine.RerollsLeft.Should().Be(1);
        _engine.LastResult.Should().BeSameAs(previous);
    }

    /// <summary>Un nouvel event ou un changement de personnage oublie l'attente en cours.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SessionRemiseAZero_OublieLAttente(bool changeRank)
    {
        _engine.SetEquippedTraits([new Trait("v", "Vagabond", "", TraitCategory.Origine,
            Effects: [new TraitEffect(TraitEffectType.Threshold, -1, Trigger: EffectTrigger.OnReroll)])]);
        _engine.BeginRoll();
        _engine.ReceiveRandom(123);
        _engine.Mode = Avantage;
        _engine.BeginReroll();
        _engine.ReceiveRandom(999);

        if (changeRank) _engine.ChangeRank(RankKey.Aventurier);
        else _engine.ResetEvent();

        _engine.State.Should().Be(EngineState.Idle);
        _engine.PendingFirstSet.Should().BeNull();
        _engine.EffectivePalier.Should().Be(6, "le palier du reroll ne reste pas affiché");
    }

    private void RollTwice(int first, int second)
    {
        _engine.Mode = Avantage;
        _engine.BeginRoll();
        _engine.ReceiveRandom(first).Should().BeTrue();
        _engine.ReceiveRandom(second).Should().BeTrue();
    }

    private static Trait Forcing(RollMode mode)
        => new("force", "Force", "", TraitCategory.Job,
            Effects: [new TraitEffect(TraitEffectType.RollMode, ForcedMode: mode)]);
}
