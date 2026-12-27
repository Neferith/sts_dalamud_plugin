using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using STSPlugin.Presentation;
using STSPlugin.Tests.UseCase.Character;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des raisons de refus affichées dans la fiche.</summary>
public sealed class EquipReasonsTests
{
    private static readonly Trait Contact = NewTrait("contact", "Spécialiste du contact", "specialiste");
    private static readonly Trait Distance = NewTrait("distance", "Spécialiste à distance", "specialiste");
    private static readonly FakeTraitRepository Traits = new(Contact, Distance);

    /// <summary>Vérifie les textes simples des traits.</summary>
    [Theory]
    [InlineData(EquipTraitResult.Success, null)]
    [InlineData(EquipTraitResult.NoSlotAvailable, "Tous les emplacements sont pris.")]
    [InlineData(EquipTraitResult.JobMismatch, "Réservé à un autre job.")]
    [InlineData(EquipTraitResult.AlreadyEquipped, "Déjà équipé.")]
    [InlineData(EquipTraitResult.CertificationRequired, "S'obtient par certification.")]
    [InlineData(EquipTraitResult.TraitNotFound, "Introuvable dans les règles chargées.")]
    public void Trait_ChaqueResultat(EquipTraitResult result, string? expected)
        => EquipReasons.Describe(result, new Character(), Contact, Traits).Should().Be(expected);

    /// <summary>L'incompatibilité nomme le trait déjà équipé.</summary>
    [Fact]
    public void Trait_Incompatible_NommeLAutreTrait()
        => EquipReasons.Describe(
                EquipTraitResult.ExclusivityConflict,
                new Character { EquippedTraitIds = ["inconnu", "distance"] },
                Contact,
                Traits)
            .Should().Be("Incompatible avec Spécialiste à distance.");

    /// <summary>Vérifie les textes simples des compétences.</summary>
    [Theory]
    [InlineData(EquipAbilityResult.Success, null)]
    [InlineData(EquipAbilityResult.RankTooLow, "Rang insuffisant.")]
    [InlineData(EquipAbilityResult.PreviousLevelRequired, "Il faut d'abord le niveau 2.")]
    [InlineData(EquipAbilityResult.LevelCapReached, "Limite de compétences de ce niveau atteinte pour votre rang.")]
    [InlineData(EquipAbilityResult.AlreadyMaxLevel, "Niveau maximal atteint.")]
    [InlineData(EquipAbilityResult.AbilityNotFound, "Introuvable dans les règles chargées.")]
    public void Ability_ChaqueResultat(EquipAbilityResult result, string? expected)
        => EquipReasons.Describe(result, new Character(), Ability("arme_a_feu"), targetLevel: 3)
            .Should().Be(expected);

    /// <summary>La règle répond « introuvable » pour un autre job : le texte dit la vraie raison.</summary>
    [Fact]
    public void Ability_DUnAutreJob_LeDit()
    {
        var character = new Character { JobId = "machiniste", SkillPoints = 9 };
        var result = EquipAbilityRules.Check(character, Ability("bouclier"), 1);

        EquipReasons.Describe(result, character, Ability("bouclier"), 1).Should().Be("Réservé à un autre job.");
    }

    /// <summary>Vérifie les points manquants, points offerts déduits.</summary>
    [Theory]
    [InlineData(1, 0, "Il manque 1 point.")]
    [InlineData(2, 0, "Il manque 2 points.")]
    [InlineData(2, 1, "Il manque 1 point.")]
    public void Ability_PointsManquants(int targetLevel, int freePoints, string expected)
        => EquipReasons.Describe(
                EquipAbilityResult.NotEnoughPoints,
                WithFreePoints(freePoints),
                Ability("arme_a_feu"),
                targetLevel)
            .Should().Be(expected);

    /// <summary>Après une baisse des points du MJ, le dépassement compte aussi.</summary>
    [Fact]
    public void Ability_PointsManquants_CompteLeDepassement()
    {
        var character = new Character
        {
            SkillPoints = 1,
            EquippedAbilities = [new EquippedAbility { AbilityId = "souffle", Level = 3 }],
        };

        EquipReasons.Describe(EquipAbilityResult.NotEnoughPoints, character, Ability("arme_a_feu"), 1)
            .Should().Be("Il manque 3 points.");
    }

    /// <summary>Le coût part du niveau actuel et déduit les points offerts.</summary>
    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(0, 0, 3, 3)]
    [InlineData(0, 1, 1, 0)]
    [InlineData(0, 2, 3, 1)]
    [InlineData(0, 5, 3, 0)]
    [InlineData(1, 0, 2, 1)]
    [InlineData(1, 2, 2, 0)]
    [InlineData(2, 1, 3, 1)]
    public void Cost_DeduitLesPointsOfferts(int currentLevel, int freePoints, int targetLevel, int expected)
    {
        var character = WithFreePoints(freePoints);
        if (currentLevel > 0)
            character.EquippedAbilities.Add(new EquippedAbility { AbilityId = "arme_a_feu", Level = currentLevel });

        EquipAbilityRules.Cost(character, Ability("arme_a_feu"), targetLevel).Should().Be(expected);
    }

    private static Ability Ability(string id) => SheetFakes.Abilities.GetById(id)!;

    private static Trait NewTrait(string id, string name, string group)
        => new(id, name, "", TraitCategory.RoleDps, ExclusiveGroup: group);

    private static Character WithFreePoints(int points) => new()
    {
        Certifications = [new Certification { LinkedAbilityId = "arme_a_feu", FreePoints = points }],
    };
}
