using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;

namespace STS.Domain.Tests;

/// <summary>Tests du calcul des rerolls disponibles.</summary>
public class RerollRulesTests
{
    /// <summary>Vérifie que le rang seul détermine le total sans trait.</summary>
    [Fact]
    public void Total_SansTrait_RetourneLesRerollsDuRang()
    {
        var rank = Rank.Get(RankKey.Veteran);

        RerollRules.Total(rank, []).Should().Be(2);
    }

    /// <summary>Vérifie qu'un bonus de rerolls permanent s'ajoute au rang.</summary>
    [Fact]
    public void Total_AvecTraitPermanent_AjouteLeBonusAuRang()
    {
        var rank = Rank.Get(RankKey.Veteran);
        var traits = new[]
        {
            new Trait("t1", "Test", "desc", TraitCategory.Connaissance,
                Effects: [new TraitEffect(TraitEffectType.BonusRerolls, Value: 1, Context: null)])
        };

        RerollRules.Total(rank, traits).Should().Be(3);
    }

    /// <summary>Vérifie qu'un bonus contextuel ne modifie pas le total global.</summary>
    [Fact]
    public void Total_AvecTraitContextuel_IgnoreLeBonus()
    {
        var rank = Rank.Get(RankKey.Veteran);
        var traits = new[]
        {
            new Trait("t1", "Test", "desc", TraitCategory.Connaissance,
                Effects: [new TraitEffect(TraitEffectType.BonusRerolls, Value: 1, Context: "combat")])
        };

        RerollRules.Total(rank, traits).Should().Be(2);
    }
}
