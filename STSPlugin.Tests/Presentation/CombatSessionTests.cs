using System;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des postures actives et des utilisations comptées.</summary>
public sealed class CombatSessionTests
{
    private static readonly Trait Aura = new("aura", "Aura", "", TraitCategory.RoleTank, Activation: new(ActivationMode.Stance, "Aura"));
    private static readonly Trait Oath = new("serment", "Serment", "", TraitCategory.Job, Activation: new(ActivationMode.Stance, "Serment"));
    private static readonly LimitedUse Rampart = new("rempart", "Rempart", new(1, UsagePeriod.Combat));
    private static readonly LimitedUse Horn = new("corne", "Corne d'Appel", new(2, UsagePeriod.Event));

    private static readonly LimitedUse VeteranUse = new("veteran", "Vétéran", new(1, UsagePeriod.Event), IsAutomatic: true);
    private static readonly Trait Veteran = new("veteran", "Vétéran", "", TraitCategory.Origine,
        Effects: [new(TraitEffectType.RollMode, ForcedMode: RollMode.Avantage, When: new ActionCondition("attaque", RollRules.Roll("attaque").Values))],
        UsageLimit: new(1, UsagePeriod.Event), Activation: new(ActivationMode.NextRoll, "Vétéran"));

    /// <summary>Un trait à un seul jet attend un jet qu'il concerne, puis ne vaut plus que pour ses rerolls.</summary>
    [Fact]
    public void UnSeulJet_AttendUnJetConcerne()
    {
        var session = new CombatSession();
        session.Declare(Veteran, true);
        session.Remaining(VeteranUse).Should().Be(0);

        session.CompleteRoll([Veteran], Result(RollRules.Stealth));
        session.CompleteRoll([Veteran], Result(null));
        session.IsArmed("veteran").Should().BeTrue();

        session.CompleteRoll([Veteran], Result(RollRules.Attack));
        session.IsArmed("veteran").Should().BeFalse();
        session.ActiveTraits.Should().BeEmpty();
        session.RerollTraits.Should().Equal("veteran");

        session.CompleteRoll([Veteran], Result(RollRules.Attack) with { IsReroll = true });
        session.RerollTraits.Should().Equal("veteran");
        session.CompleteRoll([Veteran], Result(RollRules.Stealth));
        session.RerollTraits.Should().BeEmpty();
    }

    /// <summary>Décocher avant le jet rend l'utilisation. Une fois utilisé, il ne s'arme plus, sauf si on l'annule.</summary>
    [Fact]
    public void UnSeulJet_UtilisationRendueOuDepensee()
    {
        var session = new CombatSession();
        session.Declare(Veteran, true);
        session.CanDeclare(Veteran).Should().BeTrue("il peut encore se décocher");
        session.Declare(Veteran, false);
        session.Remaining(VeteranUse).Should().Be(1);

        session.Declare(Veteran, true);
        session.Declare(Veteran, true);
        session.CompleteRoll([Veteran], Result(RollRules.Attack));
        session.Declare(Veteran, false);
        session.Remaining(VeteranUse).Should().Be(0);
        session.CanDeclare(Veteran).Should().BeFalse();
        session.Declare(Veteran, true);
        session.IsArmed("veteran").Should().BeFalse();

        session.Undo(VeteranUse);
        session.Declare(Veteran, true);
        session.IsArmed("veteran").Should().BeTrue();
    }

    /// <summary>Un nouveau combat, ou un trait retiré, désarme sans perdre l'utilisation.</summary>
    [Fact]
    public void UnSeulJet_DesarmeSansAvoirServi_RendLUtilisation()
    {
        var session = new CombatSession();
        session.Declare(Veteran, true);
        session.StartCombat();
        session.IsArmed("veteran").Should().BeFalse();
        session.Remaining(VeteranUse).Should().Be(1);

        var character = Guid.NewGuid();
        session.Follow(character, [Veteran]);
        session.Declare(Veteran, true);
        session.Follow(character, []);
        session.IsArmed("veteran").Should().BeFalse();
        session.Remaining(VeteranUse).Should().Be(1);
    }

    /// <summary>Les postures se cumulent, et chacune s'arrête seule.</summary>
    [Fact]
    public void Postures_ActiverEtCouper()
    {
        var session = new CombatSession();
        session.Declare(Aura, true);
        session.Declare(Oath, true);
        session.Declare(Aura, false);

        session.ActiveTraits.Should().Equal("serment");
    }

    /// <summary>Activer une posture limitée compte une utilisation. La couper ne la rend pas, et à 0 elle s'active encore.</summary>
    [Fact]
    public void Posture_Limitee_SeCompteEnLActivant()
    {
        var turret = Aura with { Id = "tourelle", Name = "Tourelle ", UsageLimit = new(1, UsagePeriod.Event) };
        var use = LimitedUse.Of(turret)!;
        var session = new CombatSession();

        session.Declare(turret, true);
        session.Declare(turret, true);
        session.Remaining(use).Should().Be(0);
        session.Declare(turret, false);
        session.Remaining(use).Should().Be(0);
        session.Declare(turret, true);
        session.ActiveTraits.Should().Equal("tourelle");

        session.Undo(use);
        session.Remaining(use).Should().Be(1);
        use.Should().Be(new LimitedUse("tourelle", "Tourelle", new(1, UsagePeriod.Event), IsAutomatic: true));
    }

    /// <summary>Une utilisation se compte et s'annule, sans passer sous zéro ni au-dessus du maximum.</summary>
    [Fact]
    public void Utilisations_CompterEtAnnuler()
    {
        var session = new CombatSession();
        session.Undo(Horn);
        session.Remaining(Horn).Should().Be(2);

        session.Use(Horn);
        session.Remaining(Horn).Should().Be(1);
        session.Use(Horn);
        session.Use(Horn);
        session.Remaining(Horn).Should().Be(0);

        session.Undo(Horn);
        session.Remaining(Horn).Should().Be(1);
        session.Remaining(Rampart).Should().Be(1);
    }

    /// <summary>Un nouveau combat coupe les postures et rend les limites par combat, pas celles de l'event.</summary>
    [Fact]
    public void StartCombat_GardeLesLimitesDeLEvent()
    {
        var session = Started();

        session.StartCombat();

        session.ActiveTraits.Should().BeEmpty();
        session.Remaining(Rampart).Should().Be(1);
        session.Remaining(Horn).Should().Be(1);
    }

    /// <summary>Un nouvel event remet tout à zéro.</summary>
    [Fact]
    public void StartEvent_RemetTout()
    {
        var session = Started();

        session.StartEvent();

        session.ActiveTraits.Should().BeEmpty();
        session.Remaining(Rampart).Should().Be(1);
        session.Remaining(Horn).Should().Be(2);
    }

    /// <summary>Changer de personnage remet tout à zéro. Recharger la même fiche ne coupe rien.</summary>
    [Fact]
    public void Follow_SelonLePersonnage()
    {
        var session = new CombatSession();
        var character = Guid.NewGuid();
        session.Follow(character, [Aura, Oath]);
        session.Declare(Aura, true);
        session.Use(Rampart);

        session.Follow(character, [Aura, Oath]);
        session.ActiveTraits.Should().Equal("aura");
        session.Remaining(Rampart).Should().Be(0);

        session.Follow(Guid.NewGuid(), [Aura, Oath]);
        session.ActiveTraits.Should().BeEmpty();
        session.Remaining(Rampart).Should().Be(1);
    }

    /// <summary>Un trait retiré pendant qu'il est actif s'arrête, même si on le remet ensuite.</summary>
    [Fact]
    public void Follow_TraitRetire_SArrete()
    {
        var session = new CombatSession();
        var character = Guid.NewGuid();
        session.Follow(character, [Aura, Oath]);
        session.Declare(Aura, true);
        session.Declare(Oath, true);

        session.Follow(character, [Oath]);
        session.Follow(character, [Aura, Oath]);

        session.ActiveTraits.Should().Equal("serment");
    }

    internal static RollResult Result(RollAction? action)
        => new(new DiceSet([1, 2, 7]), null, 1, 5, AppliedTraitEffects.None, action);

    private static CombatSession Started()
    {
        var session = new CombatSession();
        session.Declare(Aura, true);
        session.Use(Rampart);
        session.Use(Horn);
        return session;
    }
}
