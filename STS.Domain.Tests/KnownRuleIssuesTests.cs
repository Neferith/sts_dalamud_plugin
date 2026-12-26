using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Figer les bugs de règles connus sans les corriger.</summary>
public class KnownRuleIssuesTests
{
    private static DiceSet Dice(int a, int b, int c) => new([a, b, c]);

    private static RollAction Action(params string[] contexts) => new()
    {
        Id = "action",
        Name = "Action",
        Contexts = contexts.ToList()
    };

    /// <summary>Figer la perte du palier forcé lors d'un reroll interne.</summary>
    [Fact]
    public void BugConnu_RerollInternePerdLePalierForce()
    {
        // Attendu à revoir : le reroll interne devrait conserver le palier 8 de l'arme non maîtrisée.
        var roller = new FakeDiceRoller(Dice(8, 8, 8), Dice(8, 8, 8));
        var engine = StsEngine.CreateDefault(diceRoller: roller);
        engine.PalierOverride = 8;

        engine.Roll();
        engine.LastResult!.Palier.Should().Be(8);

        engine.Reroll().Should().BeTrue();
        engine.LastResult!.Palier.Should().Be(6);
    }

    /// <summary>Figer les rerolls contextuels calculés mais jamais accordés.</summary>
    [Theory]
    [InlineData("combat", 2)]
    [InlineData("social", 0)]
    public void BugConnu_RerollsContextuelsNeSontJamaisAccorde(string actionContext, int expectedComputed)
    {
        // Attendu à revoir : un bonus contextuel devrait être accordé lorsque son contexte correspond.
        var roller = new FakeDiceRoller(Dice(1, 1, 1));
        var engine = StsEngine.CreateDefault(diceRoller: roller);
        engine.SetEquippedTraits(
        [
            new Trait("contextuel", "Contextuel", "desc", TraitCategory.Origine,
                Effects: [new TraitEffect(TraitEffectType.BonusRerolls, Value: 2, Context: "combat")])
        ]);

        engine.Roll(Action(actionContext));

        engine.LastResult!.TraitEffects.BonusRerolls.Should().Be(expectedComputed);
        engine.RerollsTotal.Should().Be(1);
        engine.RerollsLeft.Should().Be(1);
    }

    /// <summary>Figer le second set tiré intérieurement en mode /random.</summary>
    [Fact]
    public void BugConnu_SecondSetTireParLePluginEnModeRandom()
    {
        // Attendu à revoir : en /random, les deux sets devraient venir du jeu plutôt que d'un tirage interne au plugin.
        var other = Dice(1, 1, 1);
        var roller = new FakeDiceRoller(other);
        var engine = StsEngine.CreateDefault(diceRoller: roller);
        engine.Mode = RollMode.Avantage;

        engine.BeginRoll();
        engine.ReceiveRandom(999).Should().BeTrue();

        roller.Calls.Should().Be(1);
        engine.LastResult!.Rejected.Should().BeSameAs(other);
    }
}
