using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests des points, des niveaux et de la maîtrise des armes.</summary>
public sealed class CharacterSkillsTests
{
    /// <summary>Une compétence absente rend AbilityNotFound.</summary>
    [Fact]
    public void Check_CompetenceNull_RetourneAbilityNotFound()
    {
        var result = Skills(NewCharacter()).Check(null, 1);

        result.Should().Be(EquipAbilityResult.AbilityNotFound);
    }

    /// <summary>Le contrôle de job actuel rend AbilityNotFound.</summary>
    [Fact]
    public void Check_JobIncompatible_RetourneAbilityNotFound()
    {
        var character = NewCharacter(jobId: "other");
        var ability = NewAbility("ability", requiredJobIds: ["required"]);

        var result = Skills(character).Check(ability, 1);

        result.Should().Be(EquipAbilityResult.AbilityNotFound);
    }

    /// <summary>Le niveau maximum actuel rend AlreadyMaxLevel.</summary>
    [Fact]
    public void Check_NiveauMaxAtteint_RetourneAlreadyMaxLevel()
    {
        var character = NewCharacter(RankKey.Novice);
        AddAbility(character, "ability", 3);

        var result = Skills(character).Check(NewAbility("ability"), 4);

        result.Should().Be(EquipAbilityResult.AlreadyMaxLevel);
    }

    /// <summary>Un niveau précédent manquant rend PreviousLevelRequired.</summary>
    [Fact]
    public void Check_NiveauPrecedentManquant_RetournePreviousLevelRequired()
    {
        var result = Skills(NewCharacter(RankKey.Novice)).Check(NewAbility("ability"), 3);

        result.Should().Be(EquipAbilityResult.PreviousLevelRequired);
    }

    /// <summary>Un rang insuffisant rend RankTooLow.</summary>
    [Fact]
    public void Check_RangInsuffisant_RetourneRankTooLow()
    {
        var character = NewCharacter(RankKey.Novice);
        AddAbility(character, "ability", 2);

        var result = Skills(character).Check(NewAbility("ability"), 3);

        result.Should().Be(EquipAbilityResult.RankTooLow);
    }

    /// <summary>Le plafond de niveau 2 rend LevelCapReached.</summary>
    [Fact]
    public void Check_PlafondNiveau2_RetourneLevelCapReached()
    {
        var character = NewCharacter(RankKey.Novice, skillPoints: 0);
        AddAbility(character, "other", 2);
        AddAbility(character, "ability", 1);

        var result = Skills(character).Check(NewAbility("ability"), 2);

        result.Should().Be(EquipAbilityResult.LevelCapReached);
    }

    /// <summary>Le plafond de niveau 3 rend LevelCapReached.</summary>
    [Fact]
    public void Check_PlafondNiveau3_RetourneLevelCapReached()
    {
        var character = NewCharacter(RankKey.Veteran, skillPoints: 0);
        AddAbility(character, "other", 3);
        AddAbility(character, "ability", 2);

        var result = Skills(character).Check(NewAbility("ability"), 3);

        result.Should().Be(EquipAbilityResult.LevelCapReached);
    }

    /// <summary>Des points insuffisants rendent NotEnoughPoints.</summary>
    [Fact]
    public void Check_PointsInsuffisants_RetourneNotEnoughPoints()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 0);
        AddAbility(character, "ability", 1);

        var result = Skills(character).Check(NewAbility("ability"), 2);

        result.Should().Be(EquipAbilityResult.NotEnoughPoints);
    }

    /// <summary>Un équipement valide rend Success sans modifier la fiche.</summary>
    [Fact]
    public void Check_CompetenceValide_RetourneSuccessSansMutation()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 5);

        var result = Skills(character).Check(NewAbility("ability"), 1);

        result.Should().Be(EquipAbilityResult.Success);
        character.EquippedAbilities.Should().BeEmpty();
    }

    /// <summary>L'arme du job est offerte jusqu'au niveau que permet le rang, sans aucun point.</summary>
    [Theory]
    [InlineData(RankKey.Novice, 2)]
    [InlineData(RankKey.Aventurier, 2)]
    [InlineData(RankKey.Veteran, 3)]
    [InlineData(RankKey.Mentor, 3)]
    public void ArmeDuJob_OfferteJusquAuNiveauDuRang(RankKey rank, int expected)
    {
        var character = NewCharacter(rank, skillPoints: 0);
        var skills = Skills(character, "katana");

        skills.FreePoints("katana").Should().Be(expected);
        for (var level = 1; level <= expected; level++)
        {
            skills.Check(Katana, level).Should().Be(EquipAbilityResult.Success);
            character.EquippedAbilities.RemoveAll(_ => true);
            AddAbility(character, "katana", level);
        }

        skills.SpentPoints.Should().Be(0);
        skills.Check(Katana, expected + 1).Should()
            .Be(expected == 3 ? EquipAbilityResult.AlreadyMaxLevel : EquipAbilityResult.RankTooLow);
    }

    /// <summary>Un niveau offert ne prend pas la place d'une autre compétence, et passe même si la limite est atteinte.</summary>
    [Fact]
    public void ArmeDuJob_IgnoreLesLimitesDeNiveau()
    {
        var character = NewCharacter(RankKey.Veteran, skillPoints: 3);
        AddAbility(character, "autre", 3);
        AddAbility(character, "katana", 2);

        Skills(character, "katana").Check(Katana, 3).Should().Be(EquipAbilityResult.Success);
        Skills(character).Check(Katana, 3).Should().Be(EquipAbilityResult.LevelCapReached);
    }

    /// <summary>Une compétence au niveau 3 grâce au job laisse la place du rang à une autre.</summary>
    [Fact]
    public void ArmeDuJob_NePrendPasDePlace()
    {
        var character = NewCharacter(RankKey.Veteran, skillPoints: 3);
        AddAbility(character, "katana", 3);
        AddAbility(character, "ability", 2);

        Skills(character, "katana").Check(NewAbility("ability"), 3).Should().Be(EquipAbilityResult.Success);
    }

    /// <summary>Changer de job remet l'ancienne arme à son prix. Rien n'est retiré.</summary>
    [Fact]
    public void ChangementDeJob_LAncienneArmeCoute()
    {
        var character = NewCharacter(RankKey.Veteran, skillPoints: 1);
        AddAbility(character, "katana", 3);

        Skills(character, "katana").SpentPoints.Should().Be(0);
        Skills(character, "arc").SpentPoints.Should().Be(3);
        Skills(character, "arc").RemainingPoints.Should().Be(0);
        Skills(character, null).SpentPoints.Should().Be(3);
    }

    /// <summary>Une certification sur l'arme du job n'ajoute rien. Sur une autre arme, elle offre ses points.</summary>
    [Fact]
    public void Certification_NeSAjoutePasALArmeDuJob()
    {
        var character = NewCharacter(RankKey.Aventurier);
        character.Certifications =
        [
            new Certification { LinkedAbilityId = "katana", FreePoints = 1 },
            new Certification { LinkedAbilityId = "arc", FreePoints = 1 },
        ];

        Skills(character, "katana").FreePoints("katana").Should().Be(2);
        Skills(character, "katana").FreePoints("arc").Should().Be(1);
        Skills(character, "katana").FreePoints("lance").Should().Be(0);
    }

    /// <summary>L'arme se lit dans les règles. Sans job, ou avec un job inconnu, il n'y en a pas.</summary>
    [Theory]
    [InlineData("samourai", true)]
    [InlineData("disparu", false)]
    [InlineData(null, false)]
    public void For_ArmeDuJobDesRegles(string? jobId, bool expected)
        => CharacterSkills.For(NewCharacter(jobId: jobId), new FakeJobs(new Job("samourai", "Samourai", PrimaryWeaponId: "katana")))
            .IsJobWeapon("katana").Should().Be(expected);

    /// <summary>L'arme du job est maîtrisée sans avoir été apprise. Une seule arme maîtrisée en main suffit.</summary>
    [Fact]
    public void HasMasteredWeapon_SelonLesArmesEnMain()
    {
        Skills(Armed("katana"), "katana").HasMasteredWeapon.Should().BeTrue();
        Skills(Armed("arc"), "katana").HasMasteredWeapon.Should().BeFalse();
        Skills(Armed("arc", "katana"), "katana").HasMasteredWeapon.Should().BeTrue();
        Skills(Armed((string?)null)).HasMasteredWeapon.Should().BeTrue();
    }

    /// <summary>Rien en main : le personnage se bat à mains nues, qu'il doit savoir faire.</summary>
    [Fact]
    public void HasMasteredWeapon_RienEnMain_MainsNues()
    {
        var character = NewCharacter();
        Skills(character, "katana").HasMasteredWeapon.Should().BeFalse();
        Skills(character, CharacterSkills.BareHandsId).HasMasteredWeapon.Should().BeTrue();

        // Une arme rangée ou un objet en main ne change rien.
        character.Inventory = [new CharacterItem { Category = ItemCategory.Item, IsEquipped = true }, new CharacterItem { Category = ItemCategory.Weapon }];
        Skills(character).HasMasteredWeapon.Should().BeFalse();

        AddAbility(character, CharacterSkills.BareHandsId, 1);
        Skills(character).HasMasteredWeapon.Should().BeTrue();
    }

    /// <summary>Chaque refus a sa raison.</summary>
    [Theory]
    [InlineData(EquipAbilityResult.Success, null)]
    [InlineData(EquipAbilityResult.RankTooLow, "Rang insuffisant.")]
    [InlineData(EquipAbilityResult.PreviousLevelRequired, "Il faut d'abord le niveau 2.")]
    [InlineData(EquipAbilityResult.LevelCapReached, "Limite de compétences de ce niveau atteinte pour votre rang.")]
    [InlineData(EquipAbilityResult.AlreadyMaxLevel, "Niveau maximal atteint.")]
    [InlineData(EquipAbilityResult.AbilityNotFound, "Introuvable dans les règles chargées.")]
    public void Describe_ChaqueResultat(EquipAbilityResult result, string? expected)
        => Skills(NewCharacter()).Describe(result, Katana, targetLevel: 3).Should().Be(expected);

    /// <summary>Le contrôle répond « introuvable » pour un autre job : le texte dit la vraie raison.</summary>
    [Fact]
    public void FindProblem_DUnAutreJob_LeDit()
        => Skills(NewCharacter(jobId: "other")).FindProblem(NewAbility("ability", ["required"]), 1)
            .Should().Be("Réservé à un autre job.");

    /// <summary>Les points manquants déduisent les points offerts et comptent un dépassement.</summary>
    [Theory]
    [InlineData(1, 0, 0, "Il manque 1 point.")]
    [InlineData(2, 0, 0, "Il manque 2 points.")]
    [InlineData(2, 1, 0, "Il manque 1 point.")]
    [InlineData(1, 0, 2, "Il manque 3 points.")]
    public void Describe_PointsManquants(int targetLevel, int freePoints, int overspent, string expected)
    {
        var character = WithFreePoints(freePoints);
        if (overspent > 0) AddAbility(character, "autre", overspent);

        Skills(character).Describe(EquipAbilityResult.NotEnoughPoints, Katana, targetLevel).Should().Be(expected);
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
        if (currentLevel > 0) AddAbility(character, "katana", currentLevel);

        Skills(character).Cost(Katana, targetLevel).Should().Be(expected);
    }

    private static readonly Ability Katana = NewAbility("katana") with { Category = AbilityCategory.Weapon };

    private static CharacterSkills Skills(CharacterModel character, string? jobWeaponId = null) => new(character, jobWeaponId);

    private static CharacterModel WithFreePoints(int points) => new()
    {
        Certifications = [new Certification { LinkedAbilityId = "katana", FreePoints = points }],
    };

    private static CharacterModel Armed(params string?[] abilityIds) => new()
    {
        Inventory = abilityIds
            .Select(id => new CharacterItem { Category = ItemCategory.Weapon, LinkedAbilityId = id, IsEquipped = true })
            .ToList(),
    };

    private sealed class FakeJobs(params Job[] jobs) : JobRepository
    {
        public IReadOnlyList<Job> GetAll() => jobs;
        public Job? GetById(string id) => jobs.FirstOrDefault(job => job.Id == id);
    }

    private static CharacterModel NewCharacter(
        RankKey rank = RankKey.Mentor, string? jobId = "job", int skillPoints = 10) => new()
    {
        RankKey = rank,
        JobId = jobId,
        SkillPoints = skillPoints,
    };

    private static Ability NewAbility(
        string id,
        IReadOnlyList<string>? requiredJobIds = null,
        int maxLevel = 3)
        => new(
            id,
            id,
            AbilityCategory.RoleDps,
            Enumerable.Range(1, maxLevel).Select(level => new AbilityLevel(level, "")).ToList(),
            requiredJobIds);

    private static void AddAbility(CharacterModel character, string id, int level)
        => character.EquippedAbilities.Add(new EquippedAbility
        {
            AbilityId = id,
            Level = level,
        });
}
