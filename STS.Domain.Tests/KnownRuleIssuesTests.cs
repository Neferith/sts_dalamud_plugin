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
}
