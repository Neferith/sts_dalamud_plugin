using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using Xunit;
using static STS.Domain.Tests.Rolls;

namespace STS.Domain.Tests;

/// <summary>Tests des jets touchés par un effet de trait, du choix de l'effet jusqu'au résultat.</summary>
public class TraitEffectConditionTests
{
    private static readonly ActionCondition Attack = Condition("attaque");
    private static readonly ActionCondition PlainRanged =
        Condition(null, ("type_attaque", "a_distance"), ("surprise", "non"));

    /// <summary>Sans contexte ni condition, l'effet touche tout, jet libre compris.</summary>
    [Fact]
    public void AppliesTo_EffetPermanent_ToucheTout()
    {
        var effect = new TraitEffect(TraitEffectType.BonusSuccess, 1);

        effect.IsPermanent.Should().BeTrue();
        effect.AppliesTo(null).Should().BeTrue();
        effect.AppliesTo(Action("discretion")).Should().BeTrue();
    }

    /// <summary>Un effet au format 25.5 compare toujours les textes, y compris ceux qui ne se traduisent pas.</summary>
    [Theory]
    [InlineData("attaque", "attaque", true)]
    [InlineData("attaque", "attaque_magique", false)]
    [InlineData("primordial", "primordial", true)]
    public void AppliesTo_AncienContexte_CompareLeTexte(string effectContext, string actionContext, bool expected)
    {
        var effect = new TraitEffect(TraitEffectType.BonusSuccess, 1, Context: effectContext);

        effect.IsPermanent.Should().BeFalse();
        effect.AppliesTo(new RollAction { Contexts = [actionContext] }).Should().Be(expected);
        effect.AppliesTo(null).Should().BeFalse();
    }

    /// <summary>« when » choisit les jets touchés.</summary>
    [Fact]
    public void AppliesTo_When_ChoisitLesJets()
    {
        var effect = new TraitEffect(TraitEffectType.BonusSuccess, 1, When: Attack);

        effect.IsPermanent.Should().BeFalse();
        effect.AppliesTo(Action("attaque")).Should().BeTrue();
        effect.AppliesTo(Action("defense")).Should().BeFalse();
    }

    /// <summary>« unless » retire des jets à « when ».</summary>
    [Theory]
    [InlineData("attaque", "a_distance", "non", false)]
    [InlineData("attaque", "a_distance", "oui", true)]
    [InlineData("attaque", "melee", "non", true)]
    [InlineData("defense", "melee", "non", false)]
    public void AppliesTo_WhenEtUnless(string typeId, string attackType, string surprise, bool expected)
    {
        var effect = new TraitEffect(TraitEffectType.MalusSuccess, 1, When: Attack, Unless: PlainRanged);

        effect.AppliesTo(Action(typeId, ("type_attaque", attackType), ("surprise", surprise))).Should().Be(expected);
    }

    /// <summary>« unless » seul touche tout le reste.</summary>
    [Fact]
    public void AppliesTo_UnlessSeul_ToucheLeReste()
    {
        var effect = new TraitEffect(TraitEffectType.BonusSuccess, 1, Unless: Attack);

        effect.IsPermanent.Should().BeFalse();
        effect.AppliesTo(Action("attaque")).Should().BeFalse();
        effect.AppliesTo(Action("defense")).Should().BeTrue();
        effect.AppliesTo(null).Should().BeTrue();
    }

    /// <summary>Un jet libre n'a aucun type d'action.</summary>
    [Fact]
    public void AppliesTo_JetLibre_NeRemplitAucunWhen()
        => new TraitEffect(TraitEffectType.BonusSuccess, 1, When: Condition(null))
            .AppliesTo(null).Should().BeFalse();

    /// <summary>Une action personnalisée de la 25.5 remplit les nouvelles conditions grâce à la traduction.</summary>
    [Fact]
    public void AppliesTo_ActionAncienne_EstTraduite()
        => new TraitEffect(TraitEffectType.BonusSuccess, 1, When: Condition("attaque", ("type_attaque", "a_distance")))
            .AppliesTo(new RollAction { Contexts = ["attaque_distance"] }).Should().BeTrue();

    /// <summary>« when » et « unless » s'examinent sur le même jet, pas chacun sur un jet différent.</summary>
    [Fact]
    public void AppliesTo_ActionADeuxJets_ExamineChaqueJet()
    {
        var effect = new TraitEffect(
            TraitEffectType.MalusSuccess, 1, When: Attack, Unless: Condition(null, ("type_attaque", "a_distance")));

        effect.AppliesTo(new RollAction { Contexts = ["attaque_melee", "attaque_distance"] }).Should().BeTrue();
        effect.AppliesTo(new RollAction { Contexts = ["attaque_distance", "defense"] }).Should().BeFalse();
    }

    /// <summary>Les précisions de l'action l'emportent sur ses anciens contextes.</summary>
    [Fact]
    public void ResolveDetails_PrecisionsPresentes_IgnoreLesContextes()
    {
        var details = Roll("defense");

        new RollAction { Contexts = ["attaque"], Details = details }.ResolveDetails().Should().Equal(details);
    }

    /// <summary>Le moteur applique les conditions à chaque type d'effet.</summary>
    [Fact]
    public void Resolve_AppliqueLesConditionsAChaqueEffet()
    {
        var trait = new Trait("t", "Trait", "", TraitCategory.Job, Effects:
        [
            new TraitEffect(TraitEffectType.BonusSuccess, 1, When: Attack),
            new TraitEffect(TraitEffectType.MalusSuccess, 2, When: Attack),
            new TraitEffect(TraitEffectType.BonusSuccessOnZero, 4, When: Attack),
            new TraitEffect(TraitEffectType.BonusSuccessOnReroll, 8, When: Attack),
            new TraitEffect(TraitEffectType.ForceRollMode, ForcedMode: RollMode.Avantage, When: Attack),
        ]);
        var dice = new DiceSet([10, 2, 3]);

        var attack = TraitEffectResolver.Resolve([trait], Action("attaque"), dice, NullStsLogger.Instance, isReroll: true);
        var defense = TraitEffectResolver.Resolve([trait], Action("defense"), dice, NullStsLogger.Instance, isReroll: true);

        attack.BonusSuccesses.Should().Be(1 + 4 + 8);
        attack.MalusSuccesses.Should().Be(2);
        attack.ForcedMode.Should().Be(RollMode.Avantage);
        TraitEffectResolver.ForcedMode([trait], Action("attaque")).Should().Be(RollMode.Avantage);
        defense.BonusSuccesses.Should().Be(0);
        defense.MalusSuccesses.Should().Be(0);
        defense.ForcedMode.Should().BeNull();
        TraitEffectResolver.ForcedMode([trait], Action("defense")).Should().BeNull();
    }

    /// <summary>Un reroll soumis à une condition n'entre pas dans le total permanent.</summary>
    [Fact]
    public void Total_RerollConditionnel_NonCompte()
    {
        var rank = Rank.Get(RankKey.Novice);
        var trait = new Trait("t", "Trait", "", TraitCategory.Origine, Effects:
        [
            new TraitEffect(TraitEffectType.BonusRerolls, 1),
            new TraitEffect(TraitEffectType.BonusRerolls, 1, When: Attack),
            new TraitEffect(TraitEffectType.BonusRerolls, 1, Unless: Attack),
        ]);

        RerollRules.Total(rank, [trait]).Should().Be(rank.Rerolls + 1);
    }

    private static RollAction Action(string typeId, params (string Characteristic, string Value)[] values)
        => new() { Id = "action", Name = "Action", Details = Roll(typeId, values) };
}
