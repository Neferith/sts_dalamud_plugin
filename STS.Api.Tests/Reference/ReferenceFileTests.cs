using System.Text.RegularExpressions;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Content.Models;
using Sts.Domain.Content.UseCases;
using Sts.Domain.DataSource;
using Sts.Domain.Repository;
using Xunit;

namespace Sts.Api.Tests.Reference;

/// <summary>Tests du fichier <c>reference.json</c> livré.</summary>
public class ReferenceFileTests
{
    /// <summary>
    /// Contextes texte qui restent dans les traits. Ils attendent les règles des jobs :
    /// aucune action ne décrit encore leurs jets.
    /// </summary>
    private static readonly string[] WaitingContexts =
    [
        "attaque_mentale", "connaissance_avantage", "creature_neant", "mort_vivant", "primordial",
    ];

    private static readonly FileDataSource Source = new();
    private static readonly IReadOnlyList<Trait> Traits = new DefaultTraitRepository(Source).GetAll();
    private static readonly IReadOnlyList<RollAction> Actions = new DefaultActionRepository(Source).GetAll();

    /// <summary>Le fichier peut être importé tel quel.</summary>
    [Fact]
    public void Fichier_CompletEtSansProbleme()
    {
        var data = TemporaryDatabase.ReferenceData;

        data.IsComplete().Should().BeTrue();
        ReferenceDataRules.FindProblems(data).Should().BeEmpty();
    }

    /// <summary>
    /// Les actions personnalisées de la 25.5 sont traduites vers des types et des valeurs qui existent.
    /// En renommer un identifiant dans le fichier casserait ces actions.
    /// </summary>
    [Fact]
    public void AnciensContextes_TraduitsVersDesTypesDeclares()
    {
        var data = TemporaryDatabase.ReferenceData;
        var catalog = ActionCatalog.From(data);

        var problems = LegacyContexts.Names
            .SelectMany(context => LegacyContexts.Translate([context]))
            .Select(roll => catalog.FindProblem(roll.TypeId, roll.Values))
            .Where(problem => problem is not null);

        LegacyContexts.Names.Should().NotBeEmpty();
        problems.Should().BeEmpty();
    }

    /// <summary>Un effet choisit ses jets par une condition, sauf s'il attend un lot suivant.</summary>
    [Fact]
    public void Effets_SansAncienContexte_SaufListeDAttente()
        => TemporaryDatabase.ReferenceData.Traits
            .SelectMany(trait => trait.Effects)
            .Select(effect => effect.Context)
            .OfType<string>()
            .Distinct()
            .Should().BeEquivalentTo(WaitingContexts);

    /// <summary>Chaque action dit ce qu'est son jet.</summary>
    [Fact]
    public void Actions_ToutesStructurees()
    {
        var data = TemporaryDatabase.ReferenceData;

        data.Actions.Should().OnlyContain(action => action.Details != null && action.Contexts.Count == 0);
        Actions.Should().OnlyContain(action => action.Details != null);
    }

    /// <summary>Une caractéristique de jet qu'aucun type n'utilise ne servirait jamais.</summary>
    [Fact]
    public void Caracteristiques_ToutesUtilisees()
    {
        var data = TemporaryDatabase.ReferenceData;

        data.Characteristics.Where(item => !item.PerEvent).Select(item => item.Id).Should().BeEquivalentTo(
            data.ActionTypes.SelectMany(type => type.Characteristics).Select(used => used.Id).Distinct());
    }

    /// <summary>Chaque milieu donne un reroll à son trait d'origine, et à lui seul.</summary>
    [Fact]
    public void Milieux_UnTraitDOrigineChacun()
    {
        var catalog = ActionCatalog.From(TemporaryDatabase.ReferenceData);
        var environments = catalog.EventCharacteristics.Should().ContainSingle().Subject;

        environments.Values.Should().HaveCount(10);
        foreach (var environment in environments.Values)
        {
            var traits = EventConditions.Apply(
                Traits, catalog, new Dictionary<string, string> { [environments.Id] = environment.Id });

            traits.Where(trait => trait.Category == TraitCategory.Origine)
                .Where(trait => trait.Effects!.Any(effect => effect.Type == TraitEffectType.Rerolls && effect.IsPermanent))
                .Select(trait => trait.Name).Should().Equal(environment.Name);
        }
    }

    /// <summary>Chaque sujet a son trait, du même nom, qui donne l'avantage sur ses jets et sur aucun autre.</summary>
    [Fact]
    public void Connaissances_UnTraitParSujet()
    {
        var topics = ActionCatalog.From(TemporaryDatabase.ReferenceData).FindCharacteristic("sujet")!.Values;
        var knowledge = Traits.Where(trait => trait.Category == TraitCategory.Connaissance).ToList();

        topics.Should().HaveCount(22);
        knowledge.Select(trait => trait.Name).Should().Equal(topics.Select(topic => topic.Name));
        foreach (var (trait, topic) in knowledge.Zip(topics))
        {
            trait.Effects.Should().ContainSingle().Which.ForcedMode.Should().Be(RollMode.Avantage);
            topics.Where(other => trait.Effects![0].AppliesTo(KnowledgeRoll(other.Id)))
                .Should().Equal(topic);
        }

        static RollAction KnowledgeRoll(string topicId)
            => new() { Details = new ActionDetails("connaissance", new Dictionary<string, string> { ["sujet"] = topicId }) };
    }

    /// <summary>Chaque job offre une arme, et les mains nues existent dans les règles.</summary>
    [Fact]
    public void Jobs_ChacunSonArme()
    {
        var weapons = TemporaryDatabase.ReferenceData.Abilities
            .Where(ability => ability.Category == "Weapon").Select(ability => ability.Id).ToList();

        TemporaryDatabase.ReferenceData.Jobs.Should().OnlyContain(job => weapons.Contains(job.PrimaryWeaponId!));
        weapons.Should().Contain(CharacterSkills.BareHandsId);
    }

    /// <summary>Les traits qui se déclarent n'agissent que déclarés. Seul le Dresseur a un effet au repos.</summary>
    [Fact]
    public void Postures_SansEffetAuRepos()
    {
        var stances = Traits.Where(trait => trait.Activation?.Mode == ActivationMode.Stance).ToList();

        stances.Select(trait => trait.Id).Should().BeEquivalentTo(
            "prestance_pretre", "aura_temerite", "serment_bouclier", "serment_epee", "garde_royale", "tourelle_magique",
            "tenacite", "arme_de_sang", "garde_renforcee", "meilleur_ami_homme");
        Stances.Apply(stances, []).Where(trait => trait.Effects!.Count > 0).Select(trait => trait.Id)
            .Should().Equal("meilleur_ami_homme");
        Stances.Apply(stances, stances.Select(trait => trait.Id).ToHashSet()).Should().OnlyContain(trait => trait.Effects!.Count > 0);
    }

    /// <summary>Les coups uniques ont leur réglage : aucun n'est cité dans le code.</summary>
    [Fact]
    public void CoupsUniques_Regles()
    {
        Traits.Where(trait => trait.Activation?.Mode == ActivationMode.NextRoll).Select(trait => trait.Id)
            .Should().BeEquivalentTo("veteran_de_guerre", "controle_combat", "barriere_mana", "decalage_ombre");
        Traits.Where(trait => trait.Effects!.Any(effect => effect.Type == TraitEffectType.OfferReroll)).Select(trait => trait.Id)
            .Should().BeEquivalentTo("attaques_coordonnees", "defense_coordonnee");

        Effect("parieur").Should().Be(new TraitEffect(TraitEffectType.ReplacementDie, 3, Trigger: EffectTrigger.OnFailure));
        Effect("controle_combat").Should().BeEquivalentTo(new { Type = TraitEffectType.BonusesOf, From = "defense" });
        Effect("barriere_mana").Should().BeEquivalentTo(
            new { Type = TraitEffectType.Successes, Value = 1, When = new { TypeId = "defense" } });
        Effect("decalage_ombre").Should().BeEquivalentTo(
            new { Type = TraitEffectType.Threshold, Value = -1, When = new { TypeId = "defense" } });

        TraitEffect Effect(string id) => Traits.Single(trait => trait.Id == id).Effects!.Single();
    }

    /// <summary>Une limite écrite dans une description est aussi comptée.</summary>
    [Fact]
    public void Limites_DitesEtComptees()
    {
        var pattern = new Regex(@"fois par (combat|event)", RegexOptions.IgnoreCase);

        Traits.Where(trait => pattern.IsMatch(trait.Description) != (trait.UsageLimit is not null))
            .Should().BeEmpty();
        var levels = TemporaryDatabase.ReferenceData.Abilities.SelectMany(ability => ability.Levels
            .Where(level => Regex.IsMatch(level.Description, "(deux|trois) fois par event") != (level.UsageLimit is not null)));
        levels.Should().BeEmpty();
    }

    /// <summary>Attaquer et se défendre demandent une arme maîtrisée. Les autres jets, non.</summary>
    [Fact]
    public void ArmeRequise_AttaqueEtDefense()
        => TemporaryDatabase.ReferenceData.ActionTypes.Where(type => type.Requirements.Contains("Weapon"))
            .Select(type => type.Id).Should().Equal("attaque", "defense");

    /// <summary>La conversion des anciennes fiches donne des sujets qui existent, sous leur nom exact.</summary>
    [Fact]
    public void AncienneConnaissance_ConvertieVersDesTraitsDeclares()
    {
        var character = new Character
        {
            EquippedTraitIds = ["connaissance_vie", "connaissance_technologie", "connaissance_monde", "connaissance_arcane"],
            QuickbarActionIds = ["connaissance_vie"],
        };

        LegacyKnowledge.Convert(character);

        character.EquippedTraitIds.Should().BeEmpty();
        character.Certifications.Should().HaveCount(18).And.OnlyContain(certification =>
            Traits.Any(trait => trait.Id == certification.LinkedOriginTraitId && trait.Name == certification.Name));
        Actions.Should().Contain(action => action.Id == character.QuickbarActionIds[0]);
    }

    /// <summary>Un reroll lié à une action vise une action que le joueur peut lancer.</summary>
    [Theory]
    [InlineData("uldien", "marchandage")]
    [InlineData("thavnairois", "alchimie")]
    [InlineData("garlemaldais", "magitek")]
    [InlineData("saltimbanque", "representation")]
    [InlineData("xaela_des_steppes", "intimidation")]
    public void RerollsDAction_ActionExistante(string traitId, string actionId)
    {
        var effect = Traits.Single(trait => trait.Id == traitId).Effects!.Single();

        effect.Type.Should().Be(TraitEffectType.Rerolls);
        effect.AppliesTo(Actions.Single(action => action.Id == actionId)).Should().BeTrue();
        effect.AppliesTo(null).Should().BeFalse();
    }

    /// <summary>Chaque Spécialiste a son type d'attaque : une réussite de plus, et un malus contre les deux autres.</summary>
    [Theory]
    [InlineData("specialiste_contact", "melee")]
    [InlineData("specialiste_distance", "a_distance")]
    [InlineData("specialiste_magie", "magique")]
    public void Specialistes_UnTypeDAttaqueChacun(string traitId, string speciality)
    {
        foreach (var attackType in new[] { "melee", "a_distance", "magique" })
        {
            var isSpeciality = attackType == speciality;
            Successes(traitId, "attaque", attackType).Should().Be((isSpeciality ? 1 : 0, isSpeciality ? 0 : 1), attackType);
            Successes(traitId, "defense", attackType).Should().Be((0, isSpeciality ? 0 : 1), attackType);
        }

        Successes(traitId, "discretion", null).Should().Be((0, 0));
    }

    /// <summary>Les actions déjà précises fixent leur type d'attaque, les autres le demandent.</summary>
    [Theory]
    [InlineData("attaque", null)]
    [InlineData("attaque_surprise", null)]
    [InlineData("attaque_melee", "melee")]
    [InlineData("attaque_distance", "a_distance")]
    [InlineData("attaque_magique", "magique")]
    [InlineData("defense", null)]
    [InlineData("defense_magique", "magique")]
    [InlineData("defense_aerienne", null)]
    public void Actions_TypeDAttaque(string actionId, string? expected)
        => Actions.Single(action => action.Id == actionId).Details!.Values
            .GetValueOrDefault("type_attaque").Should().Be(expected);

    /// <summary>La créature n'est jamais demandée : ordinaire, sauf pour l'action qui la précise.</summary>
    [Theory]
    [InlineData("defense", "ordinaire")]
    [InlineData("defense_magique", "ordinaire")]
    [InlineData("defense_aerienne", "aerienne")]
    [InlineData("attaque", null)]
    public void Actions_Creature(string actionId, string? expected)
        => Actions.Single(action => action.Id == actionId).Details!.Values
            .GetValueOrDefault("creature").Should().Be(expected);

    /// <summary>Un mode imposé ne touche que les jets que décrit le trait.</summary>
    [Theory]
    [InlineData("garde_royale", "defense", "melee", RollMode.Avantage)]
    [InlineData("garde_royale", "defense", "a_distance", RollMode.Avantage)]
    [InlineData("garde_royale", "defense", "magique", RollMode.Desavantage)]
    [InlineData("garde_royale", "attaque", "melee", null)]
    [InlineData("tenacite", "defense", "magique", RollMode.Avantage)]
    [InlineData("tenacite", "defense", "melee", null)]
    [InlineData("pistolero", "defense", "a_distance", RollMode.Desavantage)]
    [InlineData("mage_spectacle", "representation", null, RollMode.Avantage)]
    [InlineData("mage_spectacle", "discretion", null, null)]
    public void ModesImposes(string traitId, string typeId, string? attackType, RollMode? expected)
    {
        var modes = EffectsOn(traitId, typeId, attackType)
            .Where(effect => effect.Type == TraitEffectType.RollMode)
            .Select(effect => effect.ForcedMode);

        modes.Should().Equal(expected is null ? [] : [expected]);
    }

    /// <summary>Le niveau de départ annoncé est celui du premier niveau, et les suivants se suivent.</summary>
    [Fact]
    public void Competences_NiveauDeDepartExact()
        => TemporaryDatabase.ReferenceData.Abilities
            .Where(ability => !ability.Levels.Select(level => level.Level)
                .SequenceEqual(Enumerable.Range(ability.StartLevel, ability.Levels.Count)))
            .Select(ability => ability.Id)
            .Should().BeEmpty();

    /// <summary>Deux niveaux d'une compétence au même texte trahissent un copier-coller.</summary>
    [Fact]
    public void Competences_TexteDifferentAChaqueNiveau()
        => TemporaryDatabase.ReferenceData.Abilities
            .Where(ability => ability.Levels.Select(level => level.Description).Distinct().Count() < ability.Levels.Count)
            .Select(ability => ability.Id)
            .Should().BeEmpty();

    private static (int Bonus, int Malus) Successes(string traitId, string typeId, string? attackType)
    {
        var effects = EffectsOn(traitId, typeId, attackType);
        var values = effects.Where(effect => effect.Type == TraitEffectType.Successes).Select(effect => effect.Value).ToList();
        return (values.Where(value => value > 0).Sum(), -values.Where(value => value < 0).Sum());
    }

    private static List<TraitEffect> EffectsOn(string traitId, string typeId, string? attackType)
    {
        var values = new Dictionary<string, string>();
        if (attackType is not null) values["type_attaque"] = attackType;
        var roll = new RollAction { Details = new ActionDetails(typeId, values) };

        return Traits.Single(trait => trait.Id == traitId).Effects!.Where(effect => effect.AppliesTo(roll)).ToList();
    }

    private sealed class FileDataSource : IDataSource
    {
        public DataModel Load() => TemporaryDatabase.ReferenceData;
    }
}
