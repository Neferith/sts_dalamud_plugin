using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests du bonus saisi, des rerolls entre alliés, du dé de remplacement et des réussites empruntées. Aventurier : palier 6.</summary>
public class OneTimeOptionsTests
{
    private static readonly DiceSet Miss = new([1, 2, 3]);
    private static readonly DiceSet Hit = new([7, 2, 3]);

    private static readonly Trait Gambler = new("parieur", "Parieur", "", TraitCategory.Origine,
        Effects: [new(TraitEffectType.ReplacementDie, 3, Trigger: EffectTrigger.OnFailure)]);

    private static readonly Trait Oath = new("serment", "Serment", "", TraitCategory.Job, Effects:
        [new(TraitEffectType.Successes, 2, When: Condition("defense")), new(TraitEffectType.Successes, -2, When: Condition("attaque"))]);

    private static readonly Trait Control = new("controle", "Contrôle du combat", "", TraitCategory.RoleTank,
        Effects: [new(TraitEffectType.BonusesOf, From: "defense", When: Condition("attaque"))]);

    // --- bonus saisi ---

    /// <summary>Le bonus s'ajoute au jet et à ses rerolls, puis revient à 0.</summary>
    [Fact]
    public void SuccessBonus_VautPourLeJetEtSesRerolls()
    {
        var engine = Engine(new FakeDiceRoller(Miss, Hit, Miss));
        engine.SuccessBonus = 2;

        engine.Roll();
        engine.LastResult!.Successes.Should().Be(2);
        engine.SuccessBonus.Should().Be(0);

        engine.Reroll();
        engine.LastResult!.Successes.Should().Be(3);
        engine.LastResult.IsReroll.Should().BeTrue();

        engine.Roll();
        engine.LastResult!.Successes.Should().Be(0);
    }

    /// <summary>Un /random sans réponse ne dépense pas le bonus.</summary>
    [Fact]
    public void SuccessBonus_JetAnnule_Garde()
    {
        var engine = Engine();
        engine.SuccessBonus = 1;

        engine.BeginRoll();
        engine.CancelPendingRoll();
        engine.SuccessBonus.Should().Be(1);

        engine.BeginRoll();
        engine.ReceiveRandom(123);
        engine.LastResult!.Successes.Should().Be(1);
        engine.SuccessBonus.Should().Be(0);
    }

    /// <summary>Il reste entre 0 et son maximum, et un nouvel event ou un autre rang l'efface.</summary>
    [Fact]
    public void SuccessBonus_BorneEtEfface()
    {
        var engine = Engine();
        engine.SuccessBonus = 99;
        engine.SuccessBonus.Should().Be(StsEngine.MaxSuccessBonus);
        engine.SuccessBonus = -1;
        engine.SuccessBonus.Should().Be(0);

        engine.SuccessBonus = 1;
        engine.ResetEvent();
        engine.SuccessBonus.Should().Be(0);
        engine.SuccessBonus = 1;
        engine.ChangeRank(RankKey.Mentor);
        engine.SuccessBonus.Should().Be(0);
    }

    // --- rerolls entre alliés ---

    /// <summary>Un reroll reçu ne vaut que pour le jet affiché, et part avant ceux de l'event.</summary>
    [Fact]
    public void RerollRecu_DepenseEnPremier_EtPerduAuJetSuivant()
    {
        var engine = Engine(new FakeDiceRoller(Miss, Miss, Miss, Miss));
        engine.SetReceivedReroll(true);
        engine.HasReceivedReroll.Should().BeFalse("aucun jet n'est affiché");

        engine.Roll();
        engine.SetReceivedReroll(true);
        engine.SetReceivedReroll(true);
        engine.ActionRerolls.Should().Equal(new ActionReroll("reçu", 1));
        engine.Reroll();
        engine.HasReceivedReroll.Should().BeFalse();
        engine.RerollsLeft.Should().Be(1);

        engine.SetReceivedReroll(true);
        engine.HasReceivedReroll.Should().BeTrue("un autre allié peut en offrir un");
        engine.Roll();
        engine.HasReceivedReroll.Should().BeFalse();
    }

    /// <summary>Il permet un reroll quand l'event n'en a plus, se retire par erreur, et revient si le /random expire.</summary>
    [Fact]
    public void RerollRecu_SansAutreReroll_PuisAnnule()
    {
        var engine = Engine();
        engine.BeginRoll();
        engine.ReceiveRandom(123);
        engine.GiveReroll().Should().BeTrue();
        engine.CanReroll.Should().BeFalse();

        engine.SetReceivedReroll(true);
        engine.BeginReroll().Should().BeTrue();
        engine.HasReceivedReroll.Should().BeFalse();
        engine.CancelPendingRoll();
        engine.HasReceivedReroll.Should().BeTrue();

        engine.SetReceivedReroll(false);
        engine.CanReroll.Should().BeFalse();
    }

    /// <summary>Offrir un reroll en retire un à l'event. On peut le reprendre, pas plus.</summary>
    [Fact]
    public void RerollOffert_SeReprend()
    {
        var engine = Engine();

        engine.GiveReroll().Should().BeTrue();
        engine.GiveReroll().Should().BeFalse("il n'en reste plus");
        engine.RerollsLeft.Should().Be(0);
        engine.RerollsGiven.Should().Be(1);

        engine.TakeBackReroll();
        engine.TakeBackReroll();
        engine.RerollsLeft.Should().Be(1);
        engine.RerollsGiven.Should().Be(0);

        engine.GiveReroll();
        engine.ResetEvent();
        engine.RerollsLeft.Should().Be(1);
        engine.RerollsGiven.Should().Be(0);
    }

    // --- dé de remplacement ---

    /// <summary>Le dé ne se propose qu'après un jet sans aucune réussite, bonus compris.</summary>
    [Fact]
    public void De_ProposeSeulementSurUnJetRate()
    {
        var engine = Engine(new FakeDiceRoller(Hit, Miss, Miss));
        ReplacementRules.Find([Gambler], engine.LastResult).Should().BeEmpty();

        engine.Roll();
        ReplacementRules.Find([Gambler], engine.LastResult).Should().BeEmpty();
        engine.RollReplacement("Parieur", 3).Should().BeFalse();

        engine.SuccessBonus = 1;
        engine.Roll();
        ReplacementRules.Find([Gambler], engine.LastResult).Should().BeEmpty();

        engine.Roll();
        ReplacementRules.Find([Oath, Gambler], engine.LastResult).Should().Equal((Gambler, 3));
    }

    /// <summary>Son résultat devient le nombre de réussites, sans rien d'autre, et ferme les rerolls.</summary>
    [Fact]
    public void De_RemplaceLeResultat_EtFermeLesRerolls()
    {
        var engine = Engine(new FakeDiceRoller(Miss, Miss) { Die = 3 }, Oath);
        engine.Roll(Action("attaque"));

        engine.RollReplacement("Parieur", 3).Should().BeTrue();

        engine.LastResult!.Successes.Should().Be(3);
        engine.LastResult.Replacement.Should().Be(new ReplacementRoll("Parieur", 3, 3));
        engine.CanReroll.Should().BeFalse();
        engine.Reroll().Should().BeFalse();
        engine.RollReplacement("Parieur", 3).Should().BeFalse();
        engine.History.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { TotalSuccesses = 3, ReplacedBy = "Parieur", ActionName = "Action" });

        engine.Roll();
        engine.LastResult!.Replacement.Should().BeNull();
        engine.CanReroll.Should().BeTrue();
    }

    /// <summary>Avec le /random du jeu, seul un résultat possible est pris. Le palier affiché reste celui du jet.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(568)]
    public void De_ParRandom_RefuseUnAutreResultat(int impossible)
    {
        var engine = Engine();
        engine.PalierOverride = 8;
        engine.BeginRoll();
        engine.ReceiveRandom(123);

        engine.BeginReplacement("Parieur", 3).Should().BeTrue();
        engine.PendingReplacement.Should().Be(("Parieur", 3));
        engine.EffectivePalier.Should().Be(8);
        engine.ReceiveRandom(impossible).Should().BeFalse();
        engine.State.Should().Be(EngineState.WaitingDice);

        engine.ReceiveRandom(2).Should().BeTrue();
        engine.LastResult!.Successes.Should().Be(2);
        engine.State.Should().Be(EngineState.Idle);
        engine.PendingReplacement.Should().BeNull();
    }

    /// <summary>Sans réponse, rien n'est perdu : ni le jet, ni ses rerolls, ni le dé.</summary>
    [Fact]
    public void De_ParRandom_Annule()
    {
        var engine = Engine();
        engine.BeginRoll();
        engine.ReceiveRandom(123);
        engine.BeginReplacement("Parieur", 3);

        engine.CancelPendingRoll();

        engine.State.Should().Be(EngineState.Idle);
        engine.LastResult!.Replacement.Should().BeNull();
        engine.RerollsLeft.Should().Be(1);
        engine.CanReroll.Should().BeTrue();
        engine.BeginReplacement("Parieur", 3).Should().BeTrue();
    }

    // --- réussites d'un autre type de jet ---

    /// <summary>Une attaque reçoit les réussites en plus de la défense. Les malus restent.</summary>
    [Fact]
    public void ReussitesEmpruntees_BonusSeulement()
    {
        var attack = Resolve([Oath, Control], "attaque", 1, 2, 3);
        attack.BonusSuccesses.Should().Be(2);
        attack.MalusSuccesses.Should().Be(2);
        attack.BonusTraitNames.Should().Equal("Contrôle du combat");

        Resolve([Oath, Control], "defense", 1, 2, 3).BonusTraitNames.Should().Equal("Serment");
        Resolve([Control], "attaque", 1, 2, 3).Should().BeEquivalentTo(AppliedTraitEffects.None);
    }

    /// <summary>Défense Critique joue si un 0 sort. L'avantage et le palier de la défense ne suivent pas.</summary>
    [Fact]
    public void ReussitesEmpruntees_MomentRespecte_SansAvantage()
    {
        var critical = Defender(new TraitEffect(TraitEffectType.Successes, 1, When: Condition("defense"), Trigger: EffectTrigger.OnZero));
        Resolve([critical, Control], "attaque", 1, 2, 3).BonusSuccesses.Should().Be(0);
        Resolve([critical, Control], "attaque", 10, 2, 3).BonusSuccesses.Should().Be(1);

        var guard = Defender(new TraitEffect(TraitEffectType.RollMode, ForcedMode: RollMode.Avantage, When: Condition("defense")));
        Resolve([guard, Control], "attaque", 1, 2, 3).ForcedMode.Should().BeNull();
    }

    /// <summary>Le type d'attaque est gardé, et un bonus qui vaut déjà pour l'attaque ne compte pas deux fois.</summary>
    [Fact]
    public void ReussitesEmpruntees_MemesValeurs_SansDoublon()
    {
        var magic = Defender(new TraitEffect(TraitEffectType.Successes, 1, When: Condition("defense", ("type_attaque", "magique"))));
        Resolve([magic, Control], "attaque", ("type_attaque", "magique")).BonusSuccesses.Should().Be(1);
        Resolve([magic, Control], "attaque", ("type_attaque", "melee")).BonusSuccesses.Should().Be(0);

        var always = Defender(new TraitEffect(TraitEffectType.Successes, 1));
        Resolve([always, Control], "attaque", 1, 2, 3).BonusSuccesses.Should().Be(1);
    }

    // --- traits d'un reroll ---

    /// <summary>Un reroll emploie ses propres traits : ceux armés pour le jet qu'il relance.</summary>
    [Fact]
    public void Reroll_GardeLesTraitsDuJet()
    {
        var advantage = Defender(new TraitEffect(TraitEffectType.RollMode, ForcedMode: RollMode.Avantage));
        var engine = Engine(new FakeDiceRoller(Miss, Miss, Hit, Miss), advantage);
        engine.Roll();
        engine.LastResult!.Mode.Should().Be(RollMode.Avantage);

        engine.SetEquippedTraits([], [advantage]);
        engine.Reroll();
        engine.LastResult!.Mode.Should().Be(RollMode.Avantage);

        engine.Roll();
        engine.LastResult!.Mode.Should().Be(RollMode.Normal);
    }

    private static StsEngine Engine(IDiceRoller? roller = null, params Trait[] traits)
    {
        var engine = StsEngine.CreateDefault(diceRoller: roller);
        engine.SetEquippedTraits(traits);
        return engine;
    }

    private static Trait Defender(TraitEffect effect) => new("defenseur", "Défenseur", "", TraitCategory.Job, Effects: [effect]);

    private static RollAction Action(string typeId, params (string Characteristic, string Value)[] values)
        => new() { Id = "action", Name = "Action", Details = Roll(typeId, values) };

    private static AppliedTraitEffects Resolve(Trait[] traits, string typeId, params int[] dice)
        => TraitEffectResolver.Resolve(traits, Action(typeId), new DiceSet(dice), NullStsLogger.Instance);

    private static AppliedTraitEffects Resolve(Trait[] traits, string typeId, (string, string) value)
        => TraitEffectResolver.Resolve(traits, Action(typeId, value), Miss, NullStsLogger.Instance);
}
