using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;
using static Sts.Domain.RollMode;

namespace STS.Domain.Tests;

/// <summary>Tests du mode d'un jet quand le joueur et les traits en demandent plusieurs.</summary>
public class RollModeCombinationTests
{
    /// <summary>Chaque combinaison du mode choisi et de deux traits : les contraires s'annulent, les mêmes ne se cumulent pas.</summary>
    [Theory]
    [InlineData(Normal, null, null, Normal, false)]
    [InlineData(Normal, Avantage, null, Avantage, false)]
    [InlineData(Normal, Desavantage, null, Desavantage, false)]
    [InlineData(Normal, Avantage, Avantage, Avantage, false)]
    [InlineData(Normal, Avantage, Desavantage, Normal, true)]
    [InlineData(Normal, Desavantage, Avantage, Normal, true)]
    [InlineData(Avantage, null, null, Avantage, false)]
    [InlineData(Avantage, Avantage, null, Avantage, false)]
    [InlineData(Avantage, Desavantage, null, Normal, true)]
    [InlineData(Avantage, Desavantage, Desavantage, Normal, true)]
    [InlineData(Avantage, Avantage, Desavantage, Normal, true)]
    [InlineData(Desavantage, null, null, Desavantage, false)]
    [InlineData(Desavantage, Avantage, null, Normal, true)]
    [InlineData(Desavantage, Desavantage, null, Desavantage, false)]
    [InlineData(Desavantage, Desavantage, Avantage, Normal, true)]
    public void Roll_CombineLesModes(RollMode selected, RollMode? first, RollMode? second, RollMode expected, bool cancelled)
    {
        var roller = new FakeDiceRoller(new DiceSet([1, 1, 1]), new DiceSet([6, 7, 8]));
        var engine = StsEngine.CreateDefault(diceRoller: roller);
        engine.Mode = selected;
        engine.SetEquippedTraits([.. Forcing(first), .. Forcing(second)]);

        engine.Roll();

        var result = engine.LastResult!;
        result.Mode.Should().Be(expected);
        result.ModesCancelled.Should().Be(cancelled);
        (result.Rejected is null).Should().Be(expected == Normal);
        roller.Calls.Should().Be(expected == Normal ? 1 : 2);
        engine.Mode.Should().Be(selected, "le choix du joueur reste affiché");
    }

    /// <summary>En /random, deux modes contraires gardent les seuls dés du jeu.</summary>
    [Fact]
    public void ReceiveRandom_ModesContraires_UnSeulSet()
    {
        var roller = new FakeDiceRoller(new DiceSet([10, 10, 10]));
        var engine = StsEngine.CreateDefault(diceRoller: roller);
        engine.Mode = Avantage;
        engine.SetEquippedTraits([.. Forcing(Desavantage)]);

        engine.BeginRoll();
        engine.ReceiveRandom(123).Should().BeTrue();

        engine.LastResult!.Mode.Should().Be(Normal);
        engine.LastResult.ModesCancelled.Should().BeTrue();
        engine.LastResult.Chosen.Values.Should().Equal(1, 2, 3);
        roller.Calls.Should().Be(0);
    }

    /// <summary>Le reroll suit la même règle.</summary>
    [Fact]
    public void Reroll_ModesContraires_UnSeulSet()
    {
        var reroll = new DiceSet([6, 7, 8]);
        var engine = StsEngine.CreateDefault(diceRoller: new FakeDiceRoller(new DiceSet([1, 1, 1]), reroll));
        engine.Mode = Avantage;
        engine.SetEquippedTraits([.. Forcing(Desavantage)]);
        engine.Roll();

        engine.Reroll().Should().BeTrue();

        engine.LastResult!.Chosen.Should().BeSameAs(reroll);
        engine.LastResult.ModesCancelled.Should().BeTrue();
    }

    /// <summary>L'effet annoncé avant de lancer tient compte de tous les traits.</summary>
    [Fact]
    public void ForcedMode_TraitsContraires_Normal()
    {
        TraitEffectResolver.ForcedMode([.. Forcing(Avantage), .. Forcing(Desavantage)], null).Should().Be(Normal);
        TraitEffectResolver.ForcedMode([.. Forcing(Avantage), .. Forcing(Avantage)], null).Should().Be(Avantage);
        TraitEffectResolver.ForcedMode([], null).Should().BeNull();
    }

    private static Trait[] Forcing(RollMode? mode)
        => mode is null
            ? []
            : [new Trait($"trait_{mode}", $"Trait {mode}", "", TraitCategory.Job,
                Effects: [new TraitEffect(TraitEffectType.ForceRollMode, ForcedMode: mode)])];
}
