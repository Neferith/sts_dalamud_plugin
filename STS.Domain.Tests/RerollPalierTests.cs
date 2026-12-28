using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests du palier d'un reroll : palier imposé gardé, et Vagabond. Aventurier : palier 6.</summary>
public class RerollPalierTests
{
    private static readonly DiceSet Set = new([5, 6, 8]);

    /// <summary>Le palier 8 d'une arme non maîtrisée vaut aussi pour le reroll, dés du plugin ou /random.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PalierImpose_GardeAuReroll(bool gameRandom)
    {
        var engine = Engine();
        engine.PalierOverride = 8;
        Roll(engine, gameRandom);

        Reroll(engine, gameRandom);
        Reroll(engine, gameRandom);

        engine.LastResult!.Palier.Should().Be(8);
        engine.LastResult.RawSuccesses.Should().Be(1);
    }

    /// <summary>Le palier imposé ne passe pas au jet suivant.</summary>
    [Fact]
    public void PalierImpose_NePassePasAuJetSuivant()
    {
        var engine = Engine();
        engine.PalierOverride = 8;
        engine.Roll();
        engine.Reroll();

        engine.Roll();
        engine.LastResult!.Palier.Should().Be(6);
        engine.Reroll();
        engine.LastResult!.Palier.Should().Be(6);
    }

    /// <summary>Un palier imposé ne bouge ni avec Vagabond, ni avec le modificateur du MJ.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PalierImpose_IgnoreVagabondEtLeMj(bool gameRandom)
    {
        var engine = Engine(Vagabond());
        engine.PalierOverride = 8;
        engine.Modifier = 2;
        Roll(engine, gameRandom);

        Reroll(engine, gameRandom);

        engine.LastResult!.Palier.Should().Be(8);
        engine.LastResult.TraitEffects.PalierReduction.Should().Be(0);
        engine.LastResult.TraitEffects.PalierTraitNames.Should().BeEmpty();
    }

    /// <summary>Vagabond baisse le palier de 1, au reroll seulement, et dit qui l'a baissé.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Vagabond_BaisseLePalierDuReroll(bool gameRandom)
    {
        var engine = Engine(Vagabond());

        Roll(engine, gameRandom);
        engine.LastResult!.Palier.Should().Be(6);
        engine.LastResult.RawSuccesses.Should().Be(2);
        engine.LastResult.TraitEffects.PalierReduction.Should().Be(0);

        Reroll(engine, gameRandom);
        engine.LastResult!.Palier.Should().Be(5);
        engine.LastResult.RawSuccesses.Should().Be(3);
        engine.LastResult.TraitEffects.PalierReduction.Should().Be(1);
        engine.LastResult.TraitEffects.PalierTraitNames.Should().Equal("Vagabond");

        Reroll(engine, gameRandom);
        engine.LastResult!.Palier.Should().Be(5, "deux rerolls ne se cumulent pas");

        Roll(engine, gameRandom);
        engine.LastResult!.Palier.Should().Be(6);
    }

    /// <summary>Le modificateur du MJ s'ajoute, sans jamais passer sous 1.</summary>
    [Theory]
    [InlineData(2, 3, 1)]
    [InlineData(-3, 8, 1)]
    [InlineData(5, 1, 0)]
    public void Vagabond_AvecModificateur(int modifier, int expected, int reduction)
    {
        var engine = Engine(Vagabond());
        engine.Modifier = modifier;
        engine.Roll();

        engine.Reroll();

        engine.LastResult!.Palier.Should().Be(expected);
        engine.LastResult.TraitEffects.PalierReduction.Should().Be(reduction);
        engine.LastResult.TraitEffects.PalierTraitNames.Should().HaveCount(reduction);
    }

    /// <summary>L'effet n'est pas cumulable : le plus fort l'emporte.</summary>
    [Fact]
    public void Vagabond_NonCumulable()
    {
        var engine = Engine(Vagabond(), Vagabond(2, "Nomade"), Vagabond(1, "Errant"));
        engine.Roll();

        engine.Reroll();

        engine.LastResult!.Palier.Should().Be(4);
        engine.LastResult.TraitEffects.PalierTraitNames.Should().Equal("Nomade");
    }

    /// <summary>L'effet peut ne viser que certains jets.</summary>
    [Theory]
    [InlineData("combat", 5)]
    [InlineData("social", 6)]
    public void Palier_RespecteLeContexte(string context, int expected)
    {
        var engine = Engine(Vagabond(context: context));
        engine.Roll(new RollAction { Id = "action", Name = "Action", Contexts = ["combat"] });

        engine.Reroll();

        engine.LastResult!.Palier.Should().Be(expected);
    }

    /// <summary>Un effet « à chaque jet » baisse aussi le palier du premier jet, sauf s'il est imposé.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PalierAChaqueJet_VautAussiAuPremierJet(bool gameRandom)
    {
        var easier = new Trait("ombre", "Décalage d'ombre", "", TraitCategory.Job, Effects: [new(TraitEffectType.Threshold, -1)]);
        var engine = Engine(easier);

        Roll(engine, gameRandom);
        engine.LastResult!.Palier.Should().Be(5);
        engine.LastResult.TraitEffects.PalierTraitNames.Should().Equal("Décalage d'ombre");
        Reroll(engine, gameRandom);
        engine.LastResult!.Palier.Should().Be(5);

        engine.PalierOverride = 8;
        Roll(engine, gameRandom);
        engine.LastResult!.Palier.Should().Be(8);
    }

    /// <summary>Pendant l'attente du /random, le palier affiché est déjà celui du reroll.</summary>
    [Fact]
    public void EffectivePalier_PendantLeReroll_EstCeluiDuReroll()
    {
        var engine = Engine(Vagabond());
        Roll(engine, gameRandom: true);
        engine.EffectivePalier.Should().Be(6);

        engine.BeginReroll();
        engine.EffectivePalier.Should().Be(5);

        engine.CancelPendingRoll();
        engine.EffectivePalier.Should().Be(6);
    }

    private static StsEngine Engine(params Trait[] traits)
    {
        var engine = StsEngine.CreateDefault(diceRoller: new RepeatingRoller());
        engine.SetEquippedTraits([.. traits, new Trait("relances", "Relances", "", TraitCategory.Job,
            Effects: [new TraitEffect(TraitEffectType.Rerolls, 5)])]);
        return engine;
    }

    private static Trait Vagabond(int value = 1, string name = "Vagabond", string? context = null)
        => new(name, name, "", TraitCategory.Origine,
            Effects: [new TraitEffect(TraitEffectType.Threshold, -value, Context: context, Trigger: EffectTrigger.OnReroll)]);

    private static void Roll(StsEngine engine, bool gameRandom)
    {
        if (!gameRandom)
        {
            engine.Roll();
            return;
        }

        engine.BeginRoll();
        engine.ReceiveRandom(568).Should().BeTrue();
    }

    private static void Reroll(StsEngine engine, bool gameRandom)
    {
        if (!gameRandom)
        {
            engine.Reroll().Should().BeTrue();
            return;
        }

        engine.BeginReroll().Should().BeTrue();
        engine.ReceiveRandom(568).Should().BeTrue();
    }

    private sealed class RepeatingRoller : IDiceRoller
    {
        public DiceSet Roll() => Set;
        public int RollDie(int faces) => faces;
    }
}
