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

    /// <summary>Une longue liste montre d'abord les jets favorables, puis garde l'ordre des règles.</summary>
    [Fact]
    public void Create_LongueListe_JetsFavorablesDAbord()
    {
        var choice = RollChoice.Create(Knowledge, TopicCatalog(9), [Scholar("sujet_4"), Scholar("sujet_7")], null)!;

        choice.IsLong.Should().BeTrue();
        choice.Options.Select(option => option.Label).Should().Equal(
            "Sujet 4", "Sujet 7", "Sujet 1", "Sujet 2", "Sujet 3", "Sujet 5", "Sujet 6", "Sujet 8", "Sujet 9");
        choice.Options.Select(option => option.Hint).Take(3).Should().Equal("Avantage", "Avantage", "");
    }

    /// <summary>Une baisse de palier s'annonce, seule ou après les réussites.</summary>
    [Fact]
    public void Create_BaisseDePalier_Annoncee()
    {
        var easier = new Trait("ombre", "Ombre", "", TraitCategory.Job, Effects: [new(TraitEffectType.Threshold, -1)]);

        RollChoice.Create(Attack, Catalog, [easier], null)!.Options[0].Should().BeEquivalentTo(
            new { Hint = "Palier -1", HintTone = TextTone.Success });
        RollChoice.Create(Attack, Catalog, [easier, Gunner], null)!.Options[1].Hint.Should().Be("+1 réussite, palier -1");
    }

    /// <summary>Une liste courte garde l'ordre des règles : les boutons ne changent pas de place.</summary>
    [Fact]
    public void Create_ListeCourte_OrdreDesRegles()
    {
        var choice = RollChoice.Create(Knowledge, TopicCatalog(8), [Scholar("sujet_4")], null)!;

        choice.IsLong.Should().BeFalse();
        choice.Options[0].Label.Should().Be("Sujet 1");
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
        choice.Settings.Should().BeEmpty();
        choice.Options.Select(option => option.Label).Should().Equal("Défense", "Discrétion");
    }

    /// <summary>L'effet des traits s'affiche en face de chaque choix.</summary>
    [Fact]
    public void Create_AfficheLEffetDesTraits()
    {
        Hints(Attack).Should().Equal(
            ("-1 réussite", TextTone.Warning), ("+2 réussites", TextTone.Success), ("-1 réussite", TextTone.Warning));
        Hints(Defense).Should().Equal(
            ("-1 réussite, désavantage", TextTone.Warning),
            ("Désavantage", TextTone.Warning),
            ("-1 réussite, désavantage", TextTone.Warning));

        static (string, TextTone)[] Hints(RollAction action)
            => RollChoice.Create(action, Catalog, [Specialist, Gunner, Versatile], null)!.Options
                .Select(option => (option.Hint, option.HintTone)).ToArray();
    }

    /// <summary>Une valeur par défaut n'est pas demandée, mais se voit et peut changer.</summary>
    [Fact]
    public void Create_ValeurParDefaut_DevientUnReglage()
    {
        var creature = RollChoice.Create(Defense, Catalog, [], null)!.Settings.Should().ContainSingle().Subject;

        creature.Name.Should().Be("Créature");
        creature.Labels.Should().Equal("Ordinaire", "Aérienne");
        creature.Selected.Should().Be(0);
    }

    /// <summary>Changer un réglage met à jour chaque jet, son nom et l'effet des traits.</summary>
    [Fact]
    public void Select_ChangeTousLesJets()
    {
        var choice = RollChoice.Create(Defense, Catalog, [Feathers], "Mêlée")!;
        choice.Options.Should().OnlyContain(option => option.Hint.Length == 0);

        var flying = choice.Select(choice.Settings[0], 1);

        flying.Settings[0].Selected.Should().Be(1);
        flying.Options.Select(option => option.Label).Should().Equal("Mêlée", "À distance", "Magique");
        flying.Options.Should().OnlyContain(option =>
            option.Hint == "+1 réussite" && option.Action.Details!.Values["creature"] == "aerienne");
        flying.Options[0].Action.Name.Should().Be("Défense · Mêlée · Aérienne");
        flying.Options[0].IsLast.Should().BeTrue();

        var back = flying.Select(flying.Settings[0], 0);
        back.Options[0].Action.Name.Should().Be("Défense · Mêlée");
        back.Options.Should().OnlyContain(option => option.Hint.Length == 0);
    }

    /// <summary>Une action qui fixe un réglage s'ouvre dessus, sans le répéter dans son nom.</summary>
    [Fact]
    public void Create_ReglageFixeParLAction_DejaChoisi()
    {
        var action = new RollAction
        {
            Id = "aerienne", Name = "Défense contre créature aérienne", Details = Roll("defense", ("creature", "aerienne")),
        };

        var choice = RollChoice.Create(action, Catalog, [], null)!;

        choice.Settings[0].Selected.Should().Be(1);
        choice.Options[0].Action.Name.Should().Be("Défense contre créature aérienne · Mêlée");
        choice.Select(choice.Settings[0], 0).Options[0].Action.Name
            .Should().Be("Défense contre créature aérienne · Mêlée · Ordinaire");
    }

    /// <summary>Une ancienne action garde ses seuls choix quand un réglage change.</summary>
    [Fact]
    public void Select_ActionAncienne_GardeSesChoix()
    {
        var action = new RollAction { Name = "Botte", Contexts = ["attaque_melee", "attaque_magique"] };
        var choice = RollChoice.Create(action, Catalog, [], null)!;

        var surprise = choice.Select(choice.Settings[0], 1);

        surprise.Options.Select(option => option.Action.Name)
            .Should().Equal("Botte · Mêlée · Par surprise", "Botte · Magique · Par surprise");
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
