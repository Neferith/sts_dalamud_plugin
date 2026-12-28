using System;
using FluentAssertions;
using Sts.Domain;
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

    /// <summary>Les postures se cumulent, et chacune s'arrête seule.</summary>
    [Fact]
    public void Postures_ActiverEtCouper()
    {
        var session = new CombatSession();
        session.SetStance(Aura, true);
        session.SetStance(Oath, true);
        session.SetStance(Aura, false);

        session.ActiveStances.Should().Equal("serment");
    }

    /// <summary>Activer une posture limitée compte une utilisation. La couper ne la rend pas, et à 0 elle s'active encore.</summary>
    [Fact]
    public void Posture_Limitee_SeCompteEnLActivant()
    {
        var turret = Aura with { Id = "tourelle", Name = "Tourelle ", UsageLimit = new(1, UsagePeriod.Event) };
        var use = LimitedUse.Of(turret)!;
        var session = new CombatSession();

        session.SetStance(turret, true);
        session.SetStance(turret, true);
        session.Remaining(use).Should().Be(0);
        session.SetStance(turret, false);
        session.Remaining(use).Should().Be(0);
        session.SetStance(turret, true);
        session.ActiveStances.Should().Equal("tourelle");

        session.Undo(use);
        session.Remaining(use).Should().Be(1);
        use.Should().Be(new LimitedUse("tourelle", "Tourelle", new(1, UsagePeriod.Event), IsStance: true));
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

        session.ActiveStances.Should().BeEmpty();
        session.Remaining(Rampart).Should().Be(1);
        session.Remaining(Horn).Should().Be(1);
    }

    /// <summary>Un nouvel event remet tout à zéro.</summary>
    [Fact]
    public void StartEvent_RemetTout()
    {
        var session = Started();

        session.StartEvent();

        session.ActiveStances.Should().BeEmpty();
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
        session.SetStance(Aura, true);
        session.Use(Rampart);

        session.Follow(character, [Aura, Oath]);
        session.ActiveStances.Should().Equal("aura");
        session.Remaining(Rampart).Should().Be(0);

        session.Follow(Guid.NewGuid(), [Aura, Oath]);
        session.ActiveStances.Should().BeEmpty();
        session.Remaining(Rampart).Should().Be(1);
    }

    /// <summary>Un trait retiré pendant qu'il est actif s'arrête, même si on le remet ensuite.</summary>
    [Fact]
    public void Follow_TraitRetire_SArrete()
    {
        var session = new CombatSession();
        var character = Guid.NewGuid();
        session.Follow(character, [Aura, Oath]);
        session.SetStance(Aura, true);
        session.SetStance(Oath, true);

        session.Follow(character, [Oath]);
        session.Follow(character, [Aura, Oath]);

        session.ActiveStances.Should().Equal("serment");
    }

    private static CombatSession Started()
    {
        var session = new CombatSession();
        session.SetStance(Aura, true);
        session.Use(Rampart);
        session.Use(Horn);
        return session;
    }
}
