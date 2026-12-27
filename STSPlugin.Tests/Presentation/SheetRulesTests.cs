using System.Linq;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des règles d'affichage de la fiche.</summary>
public sealed class SheetRulesTests
{
    /// <summary>Vérifie les éléments réservés à d'autres jobs.</summary>
    [Fact]
    public void IsReservedToOthers_SelonLeJob()
    {
        JobCompatibility.IsReservedToOthers(null, "tank").Should().BeFalse();
        JobCompatibility.IsReservedToOthers([], "tank").Should().BeFalse();
        JobCompatibility.IsReservedToOthers(["tank", "guerrier"], "tank").Should().BeFalse();
        JobCompatibility.IsReservedToOthers(["tank"], "machiniste").Should().BeTrue();
        JobCompatibility.IsReservedToOthers(["tank"], null).Should().BeTrue();
    }

    /// <summary>Vérifie l'avertissement d'un changement de job, au singulier et au pluriel.</summary>
    [Fact]
    public void Describe_CompteLesElementsDUnAutreJob()
    {
        var character = new Character
        {
            EquippedTraitIds = ["polyvalence", "pistolero", "disparu"],
            EquippedAbilities = [new() { AbilityId = "arme_a_feu" }, new() { AbilityId = "bouclier" }],
        };

        Describe(character, "tank").Should().Be("1 trait ou compétence est réservé à un autre job. Il reste équipé.");
        Describe(character, null).Should().Be("2 traits ou compétences sont réservés à un autre job. Ils restent équipés.");
        character.EquippedTraitIds.Clear();
        Describe(character, "tank").Should().BeNull();
    }

    /// <summary>Vérifie la réputation et sa couleur.</summary>
    [Theory]
    [InlineData(6, "Reconnu (+6)", TextTone.Success)]
    [InlineData(5, "Modéré (+5)", TextTone.Normal)]
    [InlineData(0, "Inexistant (0)", TextTone.Normal)]
    [InlineData(-2, "Hostile (−2)", TextTone.Error)]
    public void ReputationLevel_NommeEtColore(int level, string text, TextTone tone)
        => SheetTexts.ReputationLevel(level).Should().Be((text, tone));

    /// <summary>Vérifie ce que donne une certification.</summary>
    [Theory]
    [InlineData("garlemaldais", null, 0, "Trait : Garlemaldais")]
    [InlineData(null, "arme_a_feu", 1, "1 point offert : Arme à feu")]
    [InlineData(null, "arme_a_feu", 2, "2 points offerts : Arme à feu")]
    [InlineData("garlemaldais", "arme_a_feu", 1, "Trait : Garlemaldais, 1 point offert : Arme à feu")]
    [InlineData("disparu", null, 0, "Trait : disparu")]
    [InlineData(null, "arme_a_feu", 0, "")]
    [InlineData(null, null, 0, "")]
    public void CertificationGrant_DecritLesDons(string? traitId, string? abilityId, int points, string expected)
        => SheetTexts.CertificationGrant(
            new Certification { LinkedOriginTraitId = traitId, LinkedAbilityId = abilityId, FreePoints = points },
            SheetFakes.Traits,
            SheetFakes.Abilities).Should().Be(expected);

    /// <summary>Vérifie l'accord des points dépensés.</summary>
    [Theory]
    [InlineData(0, "0 dépensé")]
    [InlineData(1, "1 dépensé")]
    [InlineData(8, "8 dépensés")]
    public void SpentPoints_Accorde(int points, string expected)
        => SheetTexts.SpentPoints(points).Should().Be(expected);

    /// <summary>Une arme s'apprend avec n'importe quel job.</summary>
    [Fact]
    public void IsReservedToOthers_IgnoreLesArmes()
    {
        SheetFakes.Abilities.GetById("bouclier")!.IsReservedToOthers("machiniste").Should().BeTrue();
        SheetFakes.Abilities.GetById("bouclier")!.IsReservedToOthers("tank").Should().BeFalse();
        new Ability("arc", "Arc", AbilityCategory.Weapon, [], ["tank"]).IsReservedToOthers("machiniste").Should().BeFalse();
    }

    /// <summary>Quitter un job avertit si son arme fait dépasser les points.</summary>
    [Theory]
    [InlineData(3, null)]
    [InlineData(1, "L'arme de l'ancien job n'est plus offerte : 2 dépensés sur 1.")]
    public void DescribePoints_ArmeQuiNEstPlusOfferte(int skillPoints, string? expected)
    {
        var character = new Character { EquippedAbilities = [new EquippedAbility { AbilityId = "arme_a_feu", Level = 2 }] };

        JobCompatibility.DescribePoints(
                skillPoints, new CharacterSkills(character, "arme_a_feu"), new CharacterSkills(character, "arc"))
            .Should().Be(expected);
    }

    /// <summary>Vérifie les jobs nommés, et l'identifiant d'un job inconnu.</summary>
    [Fact]
    public void ReservedLabel_NommeLesJobs()
        => JobCompatibility.ReservedLabel(["tank", "guerrier"], SheetFakes.Jobs).Should().Be("Réservé à Paladin, guerrier");

    /// <summary>Vérifie les limites d'usage.</summary>
    [Theory]
    [InlineData(UsageLimit.None, null)]
    [InlineData(UsageLimit.OncePerCombat, "1 fois par combat")]
    [InlineData(UsageLimit.TwicePerCombat, "2 fois par combat")]
    [InlineData(UsageLimit.OncePerEvent, "1 fois par event")]
    [InlineData(UsageLimit.TwicePerEvent, "2 fois par event")]
    [InlineData(UsageLimit.ThreeTimesPerEvent, "3 fois par event")]
    public void UsageLimit_EnToutesLettres(UsageLimit limit, string? expected)
        => SheetTexts.UsageLimit(limit).Should().Be(expected);

    /// <summary>Vérifie le compte des traits, et l'alerte après une baisse de rang.</summary>
    [Theory]
    [InlineData(3, 4, "3 sur 4", TextTone.Normal)]
    [InlineData(4, 4, "4 sur 4", TextTone.Normal)]
    [InlineData(4, 2, "4 sur 2", TextTone.Warning)]
    public void TraitSlots_SignaleLeDepassement(int equipped, int slots, string text, TextTone tone)
        => SheetTexts.TraitSlots(equipped, slots).Should().Be((text, tone));

    /// <summary>Vérifie les points restants.</summary>
    [Theory]
    [InlineData(10, 8, "2 points restants sur 10", TextTone.Normal)]
    [InlineData(10, 9, "1 point restant sur 10", TextTone.Normal)]
    [InlineData(10, 10, "0 point restant sur 10", TextTone.Normal)]
    [InlineData(5, 8, "8 points dépensés sur 5", TextTone.Warning)]
    public void RemainingPoints_AccordeEtSignale(int granted, int spent, string text, TextTone tone)
        => SheetTexts.RemainingPoints(granted, spent).Should().Be((text, tone));

    /// <summary>Vérifie le prix d'une compétence.</summary>
    [Theory]
    [InlineData(1, 1, "Coûte 1 point")]
    [InlineData(1, 0, "Offert")]
    [InlineData(3, 2, "Niveau 3, coûte 2 points")]
    [InlineData(2, 0, "Niveau 2, offert")]
    public void LearningCost_IndiqueLeNiveauDeDepart(int startLevel, int cost, string expected)
        => SheetTexts.LearningCost(startLevel, cost).Should().Be(expected);

    /// <summary>Vérifie les descriptions, en modification puis en lecture.</summary>
    [Fact]
    public void AbilityDescription_NiveauAtteintOuTousLesNiveaux()
    {
        var weapon = SheetFakes.Abilities.GetById("arme_a_feu")!;

        SheetTexts.AbilityDescription(weapon, 2, allLevels: false).Should().Be("Tire bien.");
        SheetTexts.AbilityDescription(weapon, 2, allLevels: true).Should().Be("Niveau 1 : Tire.\nNiveau 2 : Tire bien.");
        SheetTexts.AbilityDescription(weapon, 1, allLevels: true).Should().Be("Tire.");
        SheetTexts.AbilityDescription(weapon, 9, allLevels: false).Should().Be("Tire très bien.");
    }

    /// <summary>Sans texte au niveau atteint, la description annonce le premier niveau décrit.</summary>
    [Fact]
    public void AbilityDescription_AvantLePremierNiveauDecrit()
    {
        var late = new Ability("late", "Transe", AbilityCategory.Job, [new AbilityLevel(3, "Transe.")]);

        SheetTexts.AbilityDescription(late, 1, allLevels: true).Should().Be("À partir du niveau 3 : Transe.");
        SheetTexts.AbilityDescription(late with { Levels = [] }, 1, allLevels: true).Should().BeEmpty();
    }

    /// <summary>Vérifie les points offerts.</summary>
    [Theory]
    [InlineData(1, "1 point offert")]
    [InlineData(2, "2 points offerts")]
    public void FreePoints_Accorde(int points, string expected)
        => SheetTexts.FreePoints(points).Should().Be(expected);

    /// <summary>Vérifie les traits retrouvés, trait d'origine compris.</summary>
    [Fact]
    public void Resolve_TraitsEquipesPuisOrigine()
        => CharacterTraits.Resolve(
                new Character { EquippedTraitIds = ["polyvalence", "disparu"], OriginTraitId = "garlemaldais" },
                SheetFakes.Traits)
            .Select(trait => trait.Id).Should().Equal("polyvalence", "garlemaldais");

    /// <summary>Un trait certifié est actif sans être choisi, et une seule fois s'il l'est aussi.</summary>
    [Fact]
    public void Resolve_TraitsCertifies_SansDoublon()
        => CharacterTraits.Resolve(
                new Character
                {
                    EquippedTraitIds = ["polyvalence"],
                    OriginTraitId = "garlemaldais",
                    Certifications =
                    [
                        new Certification { LinkedOriginTraitId = "garlemaldais" },
                        new Certification { LinkedOriginTraitId = "polyvalence" },
                        new Certification { LinkedOriginTraitId = "disparu" },
                    ],
                },
                SheetFakes.Traits)
            .Select(trait => trait.Id).Should().Equal("polyvalence", "garlemaldais");

    private static string? Describe(Character character, string? jobId)
        => JobCompatibility.Describe(character, jobId, SheetFakes.Traits, SheetFakes.Abilities);
}
