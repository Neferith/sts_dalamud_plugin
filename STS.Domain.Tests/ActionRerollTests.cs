using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests des rerolls liés à une action : un par event, dépensé avant les rerolls normaux.</summary>
public class ActionRerollTests
{
    private static readonly RollAction Bargaining = new() { Id = "m", Name = "Marchandage", Details = Roll("marchandage") };
    private static readonly RollAction Stealth = new() { Id = "d", Name = "Discrétion", Details = Roll("discretion") };
    private static readonly Trait Uldien = Merchant("uldien", "Ul'dien");

    /// <summary>Il ne compte que pour son action, jamais dans le total de l'event.</summary>
    [Fact]
    public void ActionRerolls_SeulementPourSonAction()
    {
        var engine = Engine(Uldien);

        engine.ActionRerolls.Should().BeEmpty("aucun jet n'est lancé");
        engine.Roll(Bargaining);
        engine.ActionRerolls.Should().Equal(new ActionReroll("Ul'dien", 1));
        engine.RerollsTotal.Should().Be(1);

        engine.Roll(Stealth);
        engine.ActionRerolls.Should().BeEmpty();
        engine.Roll();
        engine.ActionRerolls.Should().BeEmpty();
    }

    /// <summary>Il part en premier, puis viennent les rerolls normaux.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reroll_DepenseDAbordCeluiDeLAction(bool gameRandom)
    {
        var engine = Engine(Uldien);
        Launch(engine, Bargaining, gameRandom);

        Reroll(engine, gameRandom).Should().BeTrue();
        engine.ActionRerolls.Should().BeEmpty();
        engine.RerollsLeft.Should().Be(1);

        Reroll(engine, gameRandom).Should().BeTrue();
        engine.RerollsLeft.Should().Be(0);
        engine.CanReroll.Should().BeFalse();
        Reroll(engine, gameRandom).Should().BeFalse();
    }

    /// <summary>Sans reroll normal, il reste possible sur son action et refusé ailleurs.</summary>
    [Fact]
    public void CanReroll_SansRerollNormal()
    {
        var engine = Engine(Uldien);
        engine.Roll(Stealth);
        engine.Reroll().Should().BeTrue();
        engine.CanReroll.Should().BeFalse();

        engine.Roll(Bargaining);
        engine.CanReroll.Should().BeTrue();
        engine.Reroll().Should().BeTrue();

        engine.Roll(Bargaining);
        engine.CanReroll.Should().BeFalse("un seul par event");
    }

    /// <summary>Un reroll sans réponse au /random est rendu, là où il a été pris.</summary>
    [Fact]
    public void CancelPendingRoll_RendCeluiDeLAction()
    {
        var engine = Engine(Uldien);
        Launch(engine, Bargaining, gameRandom: true);
        engine.BeginReroll().Should().BeTrue();
        engine.ActionRerolls.Should().BeEmpty();

        engine.CancelPendingRoll();

        engine.ActionRerolls.Should().Equal(new ActionReroll("Ul'dien", 1));
        engine.RerollsLeft.Should().Be(1);
    }

    /// <summary>Deux traits sur la même action donnent chacun le leur.</summary>
    [Fact]
    public void ActionRerolls_DeuxTraits_UnChacun()
    {
        var engine = Engine(Uldien, Merchant("negociant", "Négociant"));
        engine.Roll(Bargaining);

        engine.Reroll();

        engine.ActionRerolls.Should().Equal(new ActionReroll("Négociant", 1));
    }

    /// <summary>Un nouvel event les rend.</summary>
    [Fact]
    public void ResetEvent_RendLesRerollsDAction()
    {
        var engine = Engine(Uldien);
        engine.Roll(Bargaining);
        engine.Reroll();

        engine.ResetEvent();
        engine.Roll(Bargaining);

        engine.ActionRerolls.Should().ContainSingle();
    }

    private static Trait Merchant(string id, string name) => new(id, name, "", TraitCategory.Origine,
        Effects: [new TraitEffect(TraitEffectType.BonusRerolls, 1, When: Condition("marchandage"))]);

    private static StsEngine Engine(params Trait[] traits)
    {
        var engine = StsEngine.CreateDefault();
        engine.SetEquippedTraits(traits);
        return engine;
    }

    private static void Launch(StsEngine engine, RollAction action, bool gameRandom)
    {
        if (gameRandom)
        {
            engine.BeginRoll(action);
            engine.ReceiveRandom(123);
        }
        else
        {
            engine.Roll(action);
        }
    }

    private static bool Reroll(StsEngine engine, bool gameRandom)
        => gameRandom ? engine.BeginReroll() && engine.ReceiveRandom(123) : engine.Reroll();
}
