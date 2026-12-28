using FluentAssertions;
using Sts.Domain;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests des traits qui n'agissent que si le joueur les active.</summary>
public class StancesTests
{
    private static readonly TraitEffect Bonus = new(TraitEffectType.Successes, 1);
    private static readonly TraitEffect Malus = new(TraitEffectType.Successes, -1, WhenInactive: true);
    private static readonly Trait Permanent = new("polyvalence", "Polyvalence", "", TraitCategory.RoleDps, Effects: [Bonus]);
    private static readonly Trait Aura = new("aura", "Aura", "", TraitCategory.RoleTank, Effects: [Bonus], Activation: new(ActivationMode.Stance, "Aura"));
    private static readonly Trait Friend = new("ami", "Ami", "", TraitCategory.Job, Effects: [Bonus, Malus], Activation: new(ActivationMode.Stance, "Créature à portée"));

    /// <summary>Coupée, une posture n'a aucun effet, sauf ceux prévus pour ce cas.</summary>
    [Fact]
    public void Apply_PosturesCoupees()
    {
        var traits = Stances.Apply([Permanent, Aura, Friend], []);

        traits.Select(trait => trait.Id).Should().Equal("polyvalence", "aura", "ami");
        traits[0].Effects.Should().Equal(Bonus);
        traits[1].Effects.Should().BeEmpty();
        traits[2].Effects.Should().Equal(Malus);
    }

    /// <summary>Active, elle remplace les effets du repos par les siens. Les autres postures ne bougent pas.</summary>
    [Fact]
    public void Apply_PostureActive()
    {
        var traits = Stances.Apply([Permanent, Aura, Friend], ["ami", "inconnue"]);

        traits[1].Effects.Should().BeEmpty();
        traits[2].Effects.Should().Equal(Bonus);
    }
}
