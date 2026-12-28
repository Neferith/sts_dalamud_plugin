using System.Linq;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des lignes de l'onglet Combat.</summary>
public sealed class CombatRowsTests
{
    private static readonly Trait Aura = new("aura", "Aura de témérité", "Attaque avec avantage.", TraitCategory.RoleTank,
        Effects: [new TraitEffect(TraitEffectType.RollMode, ForcedMode: RollMode.Avantage)], Activation: new(ActivationMode.Stance, "Aura de témérité"));

    private static readonly Trait Friend = new("ami", "Meilleur ami de l'Homme", "Une créature aide.", TraitCategory.Job,
        Effects:
        [
            new TraitEffect(TraitEffectType.Successes, 1, When: new ActionCondition("attaque", new System.Collections.Generic.Dictionary<string, string>())),
            new TraitEffect(TraitEffectType.Successes, 1, When: new ActionCondition("defense", new System.Collections.Generic.Dictionary<string, string>())),
            new TraitEffect(TraitEffectType.Successes, -1, WhenInactive: true),
        ],
        Activation: new(ActivationMode.Stance, "Créature à portée"));

    /// <summary>Seuls les traits à déclarer ont une ligne. Coupée, elle n'annonce rien.</summary>
    [Fact]
    public void Postures_UneLigneParTraitADeclarer()
    {
        var row = StanceRow.Create([SheetFakes.Traits.GetById("polyvalence")!, Aura], []).Should().ContainSingle().Subject;

        row.Should().Be(new StanceRow("aura", "Aura de témérité", "Attaque avec avantage.", false, "", TextTone.Muted));
        StanceRow.Create([Aura], ["aura"]).Single().Should().BeEquivalentTo(
            new { IsActive = true, State = "Active", Tone = TextTone.Success });
    }

    /// <summary>Une posture qui agit aussi au repos dit ce qu'elle donne dans les deux cas, et de quel trait elle vient.</summary>
    [Theory]
    [InlineData(false, "-1 réussite", TextTone.Warning)]
    [InlineData(true, "+1 réussite", TextTone.Success)]
    public void Postures_EffetAuRepos(bool active, string state, TextTone tone)
        => StanceRow.Create([Friend], active ? ["ami"] : []).Single().Should().Be(new StanceRow(
            "ami", "Créature à portée", "Meilleur ami de l'Homme : Une créature aide.", active, state, tone));

    /// <summary>Traits et compétences limités, par combat d'abord, avec la limite du niveau atteint.</summary>
    [Fact]
    public void Limites_ParCombatPuisParEvent()
    {
        var limited = new Trait("sang", "Bain de sang", "", TraitCategory.Job, UsageLimit: new(1, UsagePeriod.Event));
        var abilities = SheetFakes.AbilitiesWith(
            new Ability("corne", "Corne d'Appel ", AbilityCategory.Job,
                [new AbilityLevel(1, ""), new AbilityLevel(2, "", new(2, UsagePeriod.Event))], UsageLimit: new(1, UsagePeriod.Event)),
            new Ability("rempart", "Rempart", AbilityCategory.RoleTank, [new AbilityLevel(1, "")], UsageLimit: new(1, UsagePeriod.Combat)),
            new Ability("arc", "Arc", AbilityCategory.Weapon, [new AbilityLevel(1, "")]));
        var character = new Character
        {
            EquippedAbilities =
            [
                new EquippedAbility { AbilityId = "corne", Level = 2 },
                new EquippedAbility { AbilityId = "rempart", Level = 1 },
                new EquippedAbility { AbilityId = "arc", Level = 1 },
                new EquippedAbility { AbilityId = "disparue", Level = 1 },
            ],
        };

        LimitedUse.Of(character, [Aura, limited], abilities).Should().Equal(
            new LimitedUse("rempart", "Rempart", new(1, UsagePeriod.Combat)),
            new LimitedUse("sang", "Bain de sang", new(1, UsagePeriod.Event)),
            new LimitedUse("corne", "Corne d'Appel", new(2, UsagePeriod.Event)));
    }
}
