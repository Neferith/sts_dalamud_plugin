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

    /// <summary>Vérifie les traits retrouvés, trait d'origine compris.</summary>
    [Fact]
    public void Resolve_TraitsEquipesPuisOrigine()
        => CharacterTraits.Resolve(
                new Character { EquippedTraitIds = ["polyvalence", "disparu"], OriginTraitId = "garlemaldais" },
                SheetFakes.Traits)
            .Select(trait => trait.Id).Should().Equal("polyvalence", "garlemaldais");

    private static string? Describe(Character character, string? jobId)
        => JobCompatibility.Describe(character, jobId, SheetFakes.Traits, SheetFakes.Abilities);
}
