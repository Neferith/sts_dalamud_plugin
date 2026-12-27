using System;
using FluentAssertions;
using Sts.Domain;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des postures actives et des utilisations comptées.</summary>
public sealed class CombatSessionTests
{
    private static readonly Trait Aura = new("aura", "Aura", "", TraitCategory.RoleTank, Stance: "Aura");
    private static readonly Trait Oath = new("serment", "Serment", "", TraitCategory.Job, Stance: "Serment");
    private static readonly LimitedUse Rampart = new("rempart", "Rempart", UsageLimit.OncePerCombat);
    private static readonly LimitedUse Horn = new("corne", "Corne d'Appel", UsageLimit.TwicePerEvent);

    /// <summary>Les postures se cumulent, et chacune s'arrête seule.</summary>
    [Fact]
    public void Postures_ActiverEtCouper()
    {
        var session = new CombatSession();
        session.SetStance("aura", true);
        session.SetStance("serment", true);
        session.SetStance("aura", false);

        session.ActiveStances.Should().Equal("serment");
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
        session.SetStance("aura", true);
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
        session.SetStance("aura", true);
        session.SetStance("serment", true);

        session.Follow(character, [Oath]);
        session.Follow(character, [Aura, Oath]);

        session.ActiveStances.Should().Equal("serment");
    }

    private static CombatSession Started()
    {
        var session = new CombatSession();
        session.SetStance("aura", true);
        session.Use(Rampart);
        session.Use(Horn);
        return session;
    }
}
