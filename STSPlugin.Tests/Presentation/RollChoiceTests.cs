using System;
using System.Linq;
using FluentAssertions;
using Sts.Domain;
using STSPlugin.Presentation;
using Xunit;
using static STSPlugin.Tests.Presentation.RollRules;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du choix proposé quand une action ne dit pas tout.</summary>
public sealed class RollChoiceTests
{
    /// <summary>« Attaque » demande son type, dans l'ordre des règles, et nomme le jet choisi.</summary>
    [Fact]
    public void Create_ActionAPreciser_ProposeChaqueValeur()
    {
        var choice = RollChoice.Create(Attack, Catalog, [], lastLabel: null)!;

        choice.ActionName.Should().Be("Attaque");
        choice.Question.Should().Be("Type d'attaque");
        choice.Options.Select(option => option.Label).Should().Equal("Mêlée", "À distance", "Magique");
        choice.Options.Select(option => option.Action.Name)
            .Should().Equal("Attaque · Mêlée", "Attaque · À distance", "Attaque · Magique");
        choice.Options.Should().OnlyContain(option =>
            option.Action.Id == "attaque" && !option.IsLast && option.Hint.Length == 0
            && option.Action.Requirements.Contains(ActionRequirementType.Weapon));
        choice.Options[1].Action.Details!.Values.Should().Contain("type_attaque", "a_distance").And.Contain("surprise", "non");
    }

    /// <summary>Une action déjà précise, ou inconnue des règles, se lance sans question.</summary>
    [Fact]
    public void Create_RienADemander_PasDeChoix()
    {
        RollChoice.Create(Stealth, Catalog, [], null).Should().BeNull();
        RollChoice.Create(new RollAction { Contexts = ["attaque_melee"] }, Catalog, [], null).Should().BeNull();
        RollChoice.Create(new RollAction { Contexts = ["primordial"] }, Catalog, [], null).Should().BeNull();
    }

    /// <summary>Sans question, l'action garde son nom et prend quand même les prérequis de son type.</summary>
    [Fact]
    public void Ready_ActionPrecise_PrendLesPrerequis()
    {
        var custom = new RollAction { Id = "coup", Name = "Coup", Contexts = ["attaque_melee"] };

        var ready = RollChoice.Ready(custom, Catalog);

        ready.Name.Should().Be("Coup");
        ready.Requirements.Should().Equal(ActionRequirementType.Weapon);
        ready.Details!.Values.Should().Contain("type_attaque", "melee");
        RollChoice.Ready(new RollAction { Name = "Libre", Contexts = ["primordial"] }, Catalog).Details.Should().BeNull();
    }

    /// <summary>Une ancienne action qui compte pour plusieurs types d'action nomme aussi le type.</summary>
    [Fact]
    public void Create_PlusieursTypes_NommeLeType()
    {
        var action = new RollAction { Name = "Mixte", Contexts = ["defense_magique", "discretion"] };

        var choice = RollChoice.Create(action, Catalog, [], null)!;

        choice.Question.Should().Be("Quel jet ?");
        choice.Options.Select(option => option.Label).Should().Equal("Défense", "Discrétion");
    }

    /// <summary>L'effet des traits s'affiche en face de chaque choix.</summary>
    [Fact]
    public void Create_AfficheLEffetDesTraits()
    {
        Hints(Attack).Should().Equal(
            ("−1 réussite", TextTone.Warning), ("+2 réussites", TextTone.Success), ("−1 réussite", TextTone.Warning));
        Hints(Defense).Should().Equal(
            ("−1 réussite, désavantage", TextTone.Warning),
            ("Désavantage", TextTone.Warning),
            ("−1 réussite, désavantage", TextTone.Warning));

        static (string, TextTone)[] Hints(RollAction action)
            => RollChoice.Create(action, Catalog, [Specialist, Gunner, Versatile], null)!.Options
                .Select(option => (option.Hint, option.HintTone)).ToArray();
    }

    /// <summary>Le dernier choix est repéré ; un choix disparu des règles ne l'est plus.</summary>
    [Theory]
    [InlineData("À distance", new[] { false, true, false })]
    [InlineData("Au lasso", new[] { false, false, false })]
    public void Create_RepereLeDernierChoix(string last, bool[] expected)
        => RollChoice.Create(Attack, Catalog, [], last)!.Options
            .Select(option => option.IsLast).Should().Equal(expected);

    /// <summary>Les trois points annoncent une question.</summary>
    [Fact]
    public void ButtonLabel_AnnonceLaQuestion()
    {
        RollChoice.ButtonLabel(Attack, Catalog).Should().Be("Attaque…");
        RollChoice.ButtonLabel(Stealth, Catalog).Should().Be("Discrétion");
    }

    /// <summary>Le dernier choix est gardé par personnage et par action.</summary>
    [Fact]
    public void LastRollChoices_ParPersonnageEtParAction()
    {
        var choices = new LastRollChoices();
        var archer = Guid.NewGuid();
        var mage = Guid.NewGuid();

        choices.Remember(archer, "attaque", "Mêlée");
        choices.Remember(archer, "attaque", "À distance");
        choices.Remember(mage, "attaque", "Magique");

        choices.Find(archer, "attaque").Should().Be("À distance");
        choices.Find(mage, "attaque").Should().Be("Magique");
        choices.Find(archer, "defense").Should().BeNull();
    }
}
