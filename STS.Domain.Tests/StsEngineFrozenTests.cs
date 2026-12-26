using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Figer le comportement actuel du moteur avec des dés choisis.</summary>
public class StsEngineFrozenTests
{
    private static DiceSet Dice(int a, int b, int c) => new([a, b, c]);

    private static StsEngine Engine(FakeDiceRoller roller, RecordingStsLogger? logger = null)
        => StsEngine.CreateDefault(logger, roller);

    private static RollAction Action(params string[] contexts) => new()
    {
        Id = "action",
        Name = "Action",
        Contexts = contexts.ToList()
    };

    private static Trait TraitWith(
        TraitEffectType type,
        int value = 0,
        RollMode? forcedMode = null,
        string? context = null,
        string name = "Trait")
        => new(name, name, "desc", TraitCategory.Job,
            Effects: [new TraitEffect(type, Value: value, ForcedMode: forcedMode, Context: context)]);

    /// <summary>Figer un jet normal avec un seul set.</summary>
    [Fact]
    public void Roll_Normal_UtiliseUniquementLeSetTire()
    {
        var set = Dice(1, 5, 10);
        var roller = new FakeDiceRoller(set);
        var engine = Engine(roller);

        engine.Roll();

        var result = engine.LastResult!;
        result.Chosen.Should().BeSameAs(set);
        result.Rejected.Should().BeNull();
        result.Mode.Should().Be(RollMode.Normal);
        result.RawSuccesses.Should().Be(1);
        roller.Calls.Should().Be(1);
    }

    /// <summary>Figer la sélection du meilleur set en Avantage.</summary>
    [Fact]
    public void Roll_Avantage_ChoisitLeMeilleurSet()
    {
        var first = Dice(1, 1, 1);
        var second = Dice(6, 7, 8);
        var roller = new FakeDiceRoller(first, second);
        var engine = Engine(roller);
        engine.Mode = RollMode.Avantage;

        engine.Roll();

        var result = engine.LastResult!;
        result.Chosen.Should().BeSameAs(second);
        result.Rejected.Should().BeSameAs(first);
        result.Mode.Should().Be(RollMode.Avantage);
        roller.Calls.Should().Be(2);
    }

    /// <summary>Figer la sélection du moins bon set en Désavantage.</summary>
    [Fact]
    public void Roll_Desavantage_ChoisitLeMoinsBonSet()
    {
        var first = Dice(1, 1, 1);
        var second = Dice(6, 7, 8);
        var roller = new FakeDiceRoller(first, second);
        var engine = Engine(roller);
        engine.Mode = RollMode.Desavantage;

        engine.Roll();

        var result = engine.LastResult!;
        result.Chosen.Should().BeSameAs(first);
        result.Rejected.Should().BeSameAs(second);
        result.Mode.Should().Be(RollMode.Desavantage);
        roller.Calls.Should().Be(2);
    }

    /// <summary>Figer le choix du premier set en cas d'égalité parfaite.</summary>
    [Theory]
    [InlineData(RollMode.Avantage)]
    [InlineData(RollMode.Desavantage)]
    public void Roll_EgaliteParfaite_ChoisitLePremierSet(RollMode mode)
    {
        var first = Dice(6, 1, 1);
        var second = Dice(6, 1, 1);
        var roller = new FakeDiceRoller(first, second);
        var engine = Engine(roller);
        engine.Mode = mode;

        engine.Roll();

        engine.LastResult!.Chosen.Should().BeSameAs(first);
        engine.LastResult.Rejected.Should().BeSameAs(second);
        roller.Calls.Should().Be(2);
    }

    /// <summary>Figer le départage par le plus grand dé à nombre de succès égal.</summary>
    [Theory]
    [InlineData(RollMode.Avantage, true)]
    [InlineData(RollMode.Desavantage, false)]
    public void Roll_EgaliteDeSucces_DepartageParLeMax(RollMode mode, bool chooseSecond)
    {
        var first = Dice(6, 1, 1);
        var second = Dice(9, 1, 1);
        var roller = new FakeDiceRoller(first, second);
        var engine = Engine(roller);
        engine.Mode = mode;

        engine.Roll();

        var expectedChosen = chooseSecond ? second : first;
        var expectedRejected = chooseSecond ? first : second;
        engine.LastResult!.Chosen.Should().BeSameAs(expectedChosen);
        engine.LastResult.Rejected.Should().BeSameAs(expectedRejected);
    }

    /// <summary>Figer BonusSuccess avec contexte absent, correspondant ou différent.</summary>
    [Theory]
    [InlineData(null, "combat", 2)]
    [InlineData("combat", "combat", 2)]
    [InlineData("social", "combat", 0)]
    public void Trait_BonusSuccess_RespecteLeContexte(string? context, string actionContext, int expected)
    {
        var roller = new FakeDiceRoller(Dice(1, 1, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([TraitWith(TraitEffectType.BonusSuccess, 2, context: context, name: "Bonus")]);

        engine.Roll(Action(actionContext));

        var result = engine.LastResult!;
        result.TraitEffects.BonusSuccesses.Should().Be(expected);
        result.Successes.Should().Be(expected);
        if (expected > 0)
            result.TraitEffects.BonusTraitNames.Should().Equal("Bonus");
        else
            result.TraitEffects.BonusTraitNames.Should().BeEmpty();
    }

    /// <summary>Figer MalusSuccess avec contexte absent, correspondant ou différent.</summary>
    [Theory]
    [InlineData(null, "combat", 1, 1)]
    [InlineData("combat", "combat", 1, 1)]
    [InlineData("social", "combat", 0, 2)]
    public void Trait_MalusSuccess_RespecteLeContexte(
        string? context,
        string actionContext,
        int expectedMalus,
        int expectedSuccesses)
    {
        var roller = new FakeDiceRoller(Dice(6, 6, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([TraitWith(TraitEffectType.MalusSuccess, 1, context: context, name: "Malus")]);

        engine.Roll(Action(actionContext));

        var result = engine.LastResult!;
        result.TraitEffects.MalusSuccesses.Should().Be(expectedMalus);
        result.Successes.Should().Be(expectedSuccesses);
        if (expectedMalus > 0)
            result.TraitEffects.MalusTraitNames.Should().Equal("Malus");
        else
            result.TraitEffects.MalusTraitNames.Should().BeEmpty();
    }

    /// <summary>Figer le plancher à zéro lorsqu'un malus dépasse les succès.</summary>
    [Fact]
    public void Trait_MalusSuccess_SousZero_SuccessesRestentAPlancher()
    {
        var roller = new FakeDiceRoller(Dice(6, 6, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([TraitWith(TraitEffectType.MalusSuccess, 99, name: "Malus")]);

        engine.Roll();

        engine.LastResult!.TraitEffects.MalusSuccesses.Should().Be(99);
        engine.LastResult.Successes.Should().Be(0);
    }

    /// <summary>Figer un mode imposé sans contexte.</summary>
    [Fact]
    public void Trait_ForceRollMode_SansContexte_ImposeLeMode()
    {
        var first = Dice(1, 1, 1);
        var second = Dice(6, 6, 6);
        var roller = new FakeDiceRoller(first, second);
        var engine = Engine(roller);
        engine.SetEquippedTraits([
            TraitWith(TraitEffectType.ForceRollMode, forcedMode: RollMode.Avantage, name: "Force")
        ]);

        engine.Roll(Action("social"));

        var result = engine.LastResult!;
        result.Mode.Should().Be(RollMode.Avantage);
        result.TraitEffects.ForcedMode.Should().Be(RollMode.Avantage);
        result.Chosen.Should().BeSameAs(second);
        roller.Calls.Should().Be(2);
    }

    /// <summary>Figer un mode imposé par un contexte correspondant.</summary>
    [Fact]
    public void Trait_ForceRollMode_ContexteCorrespondant_ImposeLeMode()
    {
        var first = Dice(6, 6, 6);
        var second = Dice(1, 1, 1);
        var roller = new FakeDiceRoller(first, second);
        var engine = Engine(roller);
        engine.Mode = RollMode.Avantage;
        engine.SetEquippedTraits([
            TraitWith(TraitEffectType.ForceRollMode, forcedMode: RollMode.Desavantage, context: "combat", name: "Force")
        ]);

        engine.Roll(Action("combat"));

        var result = engine.LastResult!;
        result.Mode.Should().Be(RollMode.Desavantage);
        result.Chosen.Should().BeSameAs(second);
        roller.Calls.Should().Be(2);
    }

    /// <summary>Figer l'absence d'effet d'un mode imposé par un autre contexte.</summary>
    [Fact]
    public void Trait_ForceRollMode_AutreContexte_EstIgnore()
    {
        var roller = new FakeDiceRoller(Dice(6, 1, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([
            TraitWith(TraitEffectType.ForceRollMode, forcedMode: RollMode.Avantage, context: "social", name: "Force")
        ]);

        engine.Roll(Action("combat"));

        var result = engine.LastResult!;
        result.Mode.Should().Be(RollMode.Normal);
        result.TraitEffects.ForcedMode.Should().BeNull();
        result.Rejected.Should().BeNull();
        roller.Calls.Should().Be(1);
    }

    /// <summary>Figer BonusSuccessOnZero avec contexte absent, correspondant ou différent.</summary>
    [Theory]
    [InlineData(null, 2)]
    [InlineData("combat", 2)]
    [InlineData("social", 0)]
    public void Trait_BonusSuccessOnZero_RespecteLeContexte(string? context, int expected)
    {
        var roller = new FakeDiceRoller(Dice(10, 1, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([
            TraitWith(TraitEffectType.BonusSuccessOnZero, 2, context: context, name: "Zero")
        ]);

        engine.Roll(Action("combat"));

        var result = engine.LastResult!;
        result.TraitEffects.BonusSuccesses.Should().Be(expected);
        result.Successes.Should().Be(1 + expected);
        if (expected > 0)
            result.TraitEffects.BonusTraitNames.Should().Equal("Zero");
        else
            result.TraitEffects.BonusTraitNames.Should().BeEmpty();
    }

    /// <summary>Figer l'absence de BonusSuccessOnZero sans dix sur les dés.</summary>
    [Fact]
    public void Trait_BonusSuccessOnZero_SansDix_EstIgnore()
    {
        var roller = new FakeDiceRoller(Dice(6, 1, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([TraitWith(TraitEffectType.BonusSuccessOnZero, 2, name: "Zero")]);

        engine.Roll();

        engine.LastResult!.TraitEffects.BonusSuccesses.Should().Be(0);
        engine.LastResult.Successes.Should().Be(1);
    }

    /// <summary>Figer BonusSuccessOnReroll uniquement sur le reroll et selon le contexte.</summary>
    [Theory]
    [InlineData(null, 2)]
    [InlineData("combat", 2)]
    [InlineData("social", 0)]
    public void Trait_BonusSuccessOnReroll_RespecteLeContexte(string? context, int expected)
    {
        var roller = new FakeDiceRoller(Dice(1, 1, 1), Dice(1, 1, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([
            TraitWith(TraitEffectType.BonusSuccessOnReroll, 2, context: context, name: "Reroll")
        ]);

        engine.Roll(Action("combat"));
        engine.LastResult!.TraitEffects.BonusSuccesses.Should().Be(0);

        engine.Reroll().Should().BeTrue();

        var result = engine.LastResult!;
        result.TraitEffects.BonusSuccesses.Should().Be(expected);
        result.Successes.Should().Be(expected);
        if (expected > 0)
            result.TraitEffects.BonusTraitNames.Should().Equal("Reroll");
        else
            result.TraitEffects.BonusTraitNames.Should().BeEmpty();
    }

    /// <summary>Figer l'ajout des BonusRerolls permanents au total.</summary>
    [Fact]
    public void Trait_BonusRerolls_Permanent_AugmenteLeTotal()
    {
        var roller = new FakeDiceRoller(Dice(1, 1, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([TraitWith(TraitEffectType.BonusRerolls, 2, name: "Total")]);

        engine.RerollsTotal.Should().Be(3);
        engine.RerollsLeft.Should().Be(3);
    }

    /// <summary>Figer le comportement actuel surprenant de BonusPalier, hors liste des bugs connus.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("combat")]
    [InlineData("social")]
    public void Trait_BonusPalier_ComportementActuelIgnore(string? context)
    {
        // Comportement surprenant hors liste des bugs connus : BonusPalier ne change pas le palier, même sur reroll.
        var roller = new FakeDiceRoller(Dice(6, 6, 6), Dice(6, 6, 6));
        var engine = Engine(roller);
        engine.SetEquippedTraits([TraitWith(TraitEffectType.BonusPalier, 2, context: context, name: "Palier")]);

        engine.Roll(Action("combat"));
        engine.LastResult!.Palier.Should().Be(6);

        engine.Reroll().Should().BeTrue();
        engine.LastResult!.Palier.Should().Be(6);
    }

    /// <summary>Figer l'absence d'effet mécanique de Manual selon le contexte.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("combat")]
    [InlineData("social")]
    public void Trait_Manual_ResteSansEffetMecanique(string? context)
    {
        var roller = new FakeDiceRoller(Dice(6, 1, 1));
        var engine = Engine(roller);
        engine.SetEquippedTraits([TraitWith(TraitEffectType.Manual, 99, context: context, name: "Manual")]);

        engine.Roll(Action("combat"));

        var result = engine.LastResult!;
        result.Successes.Should().Be(1);
        result.TraitEffects.BonusSuccesses.Should().Be(0);
        result.TraitEffects.MalusSuccesses.Should().Be(0);
        result.TraitEffects.BonusRerolls.Should().Be(0);
        result.TraitEffects.ForcedMode.Should().BeNull();
        result.Mode.Should().Be(RollMode.Normal);
    }

    /// <summary>Figer le cumul des effets, l'ordre des noms et le set écarté d'un reroll interne.</summary>
    [Fact]
    public void Traits_CumulEtRerollInterne_ConserventOrdresEtSetEcarte()
    {
        var first = Dice(10, 6, 6);
        var rejected = Dice(1, 1, 1);
        var reroll = Dice(10, 10, 1);
        var roller = new FakeDiceRoller(first, rejected, reroll);
        var engine = Engine(roller);
        engine.SetEquippedTraits(
        [
            TraitWith(TraitEffectType.BonusSuccess, 1, context: "combat", name: "Bonus"),
            TraitWith(TraitEffectType.MalusSuccess, 1, name: "Malus"),
            TraitWith(TraitEffectType.BonusSuccessOnZero, 2, context: "combat", name: "Zero"),
            TraitWith(TraitEffectType.BonusSuccessOnReroll, 3, name: "Reroll"),
            TraitWith(TraitEffectType.ForceRollMode, forcedMode: RollMode.Avantage, context: "combat", name: "Force"),
            TraitWith(TraitEffectType.BonusRerolls, 1, name: "Total")
        ]);

        engine.Roll(Action("combat"));

        var initial = engine.LastResult!;
        initial.Chosen.Should().BeSameAs(first);
        initial.Rejected.Should().BeSameAs(rejected);
        initial.Mode.Should().Be(RollMode.Avantage);
        initial.RawSuccesses.Should().Be(3);
        initial.Successes.Should().Be(5);
        initial.TraitEffects.BonusTraitNames.Should().Equal("Bonus", "Zero");
        initial.TraitEffects.MalusTraitNames.Should().Equal("Malus");
        engine.RerollsTotal.Should().Be(2);

        engine.Reroll().Should().BeTrue();

        var result = engine.LastResult!;
        result.Chosen.Should().BeSameAs(reroll);
        result.Rejected.Should().BeSameAs(rejected);
        result.RawSuccesses.Should().Be(2);
        result.Successes.Should().Be(7);
        result.TraitEffects.BonusTraitNames.Should().Equal("Bonus", "Zero", "Reroll");
        result.TraitEffects.MalusTraitNames.Should().Equal("Malus");
        result.Palier.Should().Be(6);
        engine.RerollsLeft.Should().Be(1);
        roller.Calls.Should().Be(3);
    }

    /// <summary>Figer la réutilisation du set écarté lors d'un reroll en /random.</summary>
    [Fact]
    public void RerollRandom_ReutiliseLeSetEcarteSansNouveauTirage()
    {
        var other = Dice(1, 1, 1);
        var roller = new FakeDiceRoller(other);
        var engine = Engine(roller);
        engine.Mode = RollMode.Avantage;

        engine.BeginRoll();
        engine.ReceiveRandom(999).Should().BeTrue();
        var initialRejected = engine.LastResult!.Rejected;
        initialRejected.Should().BeSameAs(other);
        roller.Calls.Should().Be(1);

        engine.BeginReroll().Should().BeTrue();
        engine.ReceiveRandom(123).Should().BeTrue();

        var result = engine.LastResult!;
        result.Chosen.Values.Should().Equal(1, 2, 3);
        result.Rejected.Should().BeSameAs(initialRejected);
        result.Mode.Should().Be(RollMode.Avantage);
        roller.Calls.Should().Be(1);
    }

    /// <summary>Figer l'utilisation du palier forcé pour le jet courant.</summary>
    [Fact]
    public void PalierOverride_EstUtilisePourLeJet()
    {
        var roller = new FakeDiceRoller(Dice(7, 8, 9));
        var engine = Engine(roller);
        engine.PalierOverride = 8;

        engine.BasePalier.Should().Be(6);
        engine.EffectivePalier.Should().Be(8);
        engine.Roll();

        engine.LastResult!.Palier.Should().Be(8);
        engine.LastResult.RawSuccesses.Should().Be(2);
    }

    /// <summary>Figer la limite de huit entrées et l'ordre de l'historique.</summary>
    [Fact]
    public void History_LimiteHuitEntrees_EtGardeLesPlusRecentes()
    {
        var sets = Enumerable.Range(1, 10).Select(i => Dice(i, 1, 1)).ToArray();
        var roller = new FakeDiceRoller(sets);
        var engine = Engine(roller);

        for (var i = 0; i < 10; i++)
            engine.Roll();

        engine.History.Should().HaveCount(8);
        engine.History[0].Dice.Values[0].Should().Be(10);
        engine.History[7].Dice.Values[0].Should().Be(3);
        roller.Calls.Should().Be(10);
    }

    /// <summary>Figer ResetEvent sur la session, le palier forcé et l'historique.</summary>
    [Fact]
    public void ResetEvent_ReinitialiseLaSession_EtConserveHistorique()
    {
        var roller = new FakeDiceRoller(Dice(1, 1, 1), Dice(2, 2, 2));
        var engine = Engine(roller);
        engine.Roll();
        engine.Reroll().Should().BeTrue();
        var historyCount = engine.History.Count;
        engine.PalierOverride = 8;

        engine.ResetEvent();

        engine.HasRolled.Should().BeFalse();
        engine.LastResult.Should().BeNull();
        engine.State.Should().Be(EngineState.Idle);
        engine.RerollsLeft.Should().Be(engine.RerollsTotal);
        engine.PalierOverride.Should().BeNull();
        engine.History.Should().HaveCount(historyCount);
        engine.ReceiveRandom(123).Should().BeFalse();
    }

    /// <summary>Figer ChangeRank sur le rang, la session et le palier de base.</summary>
    [Fact]
    public void ChangeRank_MetAJourLeRang_EtReinitialiseLaSession()
    {
        var roller = new FakeDiceRoller(Dice(1, 1, 1));
        var engine = Engine(roller);
        engine.Roll();

        engine.ChangeRank(RankKey.Mentor);

        engine.CurrentRank.Should().Be(Rank.Get(RankKey.Mentor));
        engine.HasRolled.Should().BeFalse();
        engine.LastResult.Should().BeNull();
        engine.State.Should().Be(EngineState.Idle);
        engine.RerollsTotal.Should().Be(2);
        engine.RerollsLeft.Should().Be(2);
        engine.BasePalier.Should().Be(4);
    }

    /// <summary>Figer le contenu et l'ordre des logs de diagnostic.</summary>
    [Fact]
    public void Logs_Diagnostic_ConserventContenuEtOrdre()
    {
        var roller = new FakeDiceRoller(Dice(1, 1, 1));
        var logger = new RecordingStsLogger();
        var engine = Engine(roller, logger);
        engine.SetEquippedTraits([
            TraitWith(TraitEffectType.BonusSuccess, 1, context: "combat", name: "Bonus")
        ]);

        engine.Roll(Action("combat"));

        logger.DebugMessages.Should().Equal(
            "[STS] ComputeTraitEffects — 1 traits, action=Action, contexts=[combat], isReroll=False",
            "[STS] Trait 'Bonus' — type=BonusSuccess, context=combat, matches=True",
            "[STS] → BonusSuccess +1, total=1",
            "[STS] ComputeTraitEffects résultat — bonusSuccess=1, malusSuccess=0, bonusRerolls=0, forcedMode=");
    }
}
