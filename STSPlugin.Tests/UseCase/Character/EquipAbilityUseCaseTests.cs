using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using STSPlugin.Tests.Presentation;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace STSPlugin.Tests.UseCase.Character;

/// <summary>Figer le comportement actuel de l'équipement des compétences.</summary>
public sealed class EquipAbilityUseCaseTests
{
    /// <summary>Une compétence inconnue est refusée sans sauvegarde.</summary>
    [Fact]
    public async Task ExecuteAsync_CompetenceInconnue_RetourneAbilityNotFound()
    {
        var character = NewCharacter();
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository).ExecuteAsync(character, "missing", 1);

        result.Should().Be(EquipAbilityResult.AbilityNotFound);
        character.EquippedAbilities.Should().BeEmpty();
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Le contrôle de job actuel d'une compétence non-arme rend AbilityNotFound.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("other")]
    public async Task ExecuteAsync_JobIncompatible_RetourneAbilityNotFound(string? jobId)
    {
        var character = NewCharacter(jobId: jobId);
        var repository = new FakeCharacterRepository();
        var ability = NewAbility("ability", requiredJobIds: ["required"]);

        var result = await UseCase(repository, ability).ExecuteAsync(character, "ability", 1);

        result.Should().Be(EquipAbilityResult.AbilityNotFound);
        character.EquippedAbilities.Should().BeEmpty();
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Une arme ignore le contrôle de job actuel.</summary>
    [Fact]
    public async Task ExecuteAsync_ArmeAvecJobDifferent_AccepteLEquipement()
    {
        var character = NewCharacter(jobId: "other");
        var repository = new FakeCharacterRepository();
        var ability = NewAbility(
            "ability", AbilityCategory.Weapon, requiredJobIds: ["required"]);

        var result = await UseCase(repository, ability).ExecuteAsync(character, "ability", 1);

        result.Should().Be(EquipAbilityResult.Success);
        character.GetAbilityLevel("ability").Should().Be(1);
        repository.SaveCount.Should().Be(1);
    }

    /// <summary>AlreadyMaxLevel précède les contrôles de niveau et de rang.</summary>
    [Fact]
    public async Task ExecuteAsync_NiveauMaxAtteint_RetourneAlreadyMaxLevel()
    {
        var character = NewCharacter(RankKey.Novice);
        AddAbility(character, "ability", 3);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 4);

        result.Should().Be(EquipAbilityResult.AlreadyMaxLevel);
        character.GetAbilityLevel("ability").Should().Be(3);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>PreviousLevelRequired précède le contrôle de rang.</summary>
    [Fact]
    public async Task ExecuteAsync_NiveauPrecedentManquant_RetournePreviousLevelRequired()
    {
        var character = NewCharacter(RankKey.Novice);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 3);

        result.Should().Be(EquipAbilityResult.PreviousLevelRequired);
        character.EquippedAbilities.Should().BeEmpty();
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>RankTooLow précède le plafond de niveau.</summary>
    [Fact]
    public async Task ExecuteAsync_RangInsuffisant_RetourneRankTooLow()
    {
        var character = NewCharacter(RankKey.Novice);
        AddAbility(character, "ability", 2);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 3);

        result.Should().Be(EquipAbilityResult.RankTooLow);
        character.GetAbilityLevel("ability").Should().Be(2);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Le plafond de niveau 2 précède le contrôle des points.</summary>
    [Fact]
    public async Task ExecuteAsync_PlafondNiveau2Atteint_RetourneLevelCapReached()
    {
        var character = NewCharacter(RankKey.Novice, skillPoints: 0);
        AddAbility(character, "other", 2);
        AddAbility(character, "ability", 1);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 2);

        result.Should().Be(EquipAbilityResult.LevelCapReached);
        character.GetAbilityLevel("ability").Should().Be(1);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Le plafond de niveau 3 est contrôlé séparément.</summary>
    [Fact]
    public async Task ExecuteAsync_PlafondNiveau3Atteint_RetourneLevelCapReached()
    {
        var character = NewCharacter(RankKey.Veteran, skillPoints: 0);
        AddAbility(character, "other", 3);
        AddAbility(character, "ability", 2);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 3);

        result.Should().Be(EquipAbilityResult.LevelCapReached);
        character.GetAbilityLevel("ability").Should().Be(2);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Un coût supplémentaire supérieur aux points restants est refusé.</summary>
    [Fact]
    public async Task ExecuteAsync_PointsInsuffisants_RetourneNotEnoughPoints()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 0);
        AddAbility(character, "ability", 1);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 2);

        result.Should().Be(EquipAbilityResult.NotEnoughPoints);
        character.GetAbilityLevel("ability").Should().Be(1);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Une nouvelle compétence valide est ajoutée puis sauvegardée.</summary>
    [Fact]
    public async Task ExecuteAsync_NouvelleCompetence_AjouteEtSauvegarde()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 5);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 1);

        result.Should().Be(EquipAbilityResult.Success);
        character.GetAbilityLevel("ability").Should().Be(1);
        repository.SaveCount.Should().Be(1);
        repository.SavedCharacter.Should().BeSameAs(character);
    }

    /// <summary>Une compétence existante est mise à jour sans créer de doublon.</summary>
    [Fact]
    public async Task ExecuteAsync_CompetenceExistante_MetAJourEtSauvegarde()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 5);
        AddAbility(character, "ability", 1);
        var equipped = character.EquippedAbilities[0];
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 2);

        result.Should().Be(EquipAbilityResult.Success);
        character.EquippedAbilities.Should().ContainSingle();
        character.EquippedAbilities[0].Should().BeSameAs(equipped);
        equipped.Level.Should().Be(2);
        repository.SaveCount.Should().Be(1);
    }

    /// <summary>Un niveau entièrement gratuit ignore le contrôle de rang actuel.</summary>
    [Fact]
    public async Task ExecuteAsync_NiveauEntierementGratuit_IgnoreLeRang()
    {
        var character = NewCharacter(RankKey.Novice, skillPoints: 0);
        AddAbility(character, "ability", 3);
        AddFreePoints(character, "ability", 4);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability", maxLevel: 4))
            .ExecuteAsync(character, "ability", 4);

        result.Should().Be(EquipAbilityResult.Success);
        character.GetAbilityLevel("ability").Should().Be(4);
        repository.SaveCount.Should().Be(1);
    }

    /// <summary>Le use case actuel accepte une baisse sous le StartLevel.</summary>
    [Fact]
    public async Task ExecuteAsync_BaisseSousStartLevel_AccepteSansValidationSupplementaire()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 0);
        AddAbility(character, "ability", 2);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewAbility("ability", startLevel: 2))
            .ExecuteAsync(character, "ability", 1);

        result.Should().Be(EquipAbilityResult.Success);
        character.GetAbilityLevel("ability").Should().Be(1);
        repository.SaveCount.Should().Be(1);
    }

    /// <summary>Null dans RequiredJobIds laisse l'accès ouvert.</summary>
    [Fact]
    public Task ExecuteAsync_JobsNull_AccepteLEquipement()
        => VerifyJobsNonRestreints(null);

    /// <summary>Une liste vide dans RequiredJobIds laisse l'accès ouvert.</summary>
    [Fact]
    public Task ExecuteAsync_JobsVides_AccepteLEquipement()
        => VerifyJobsNonRestreints([]);

    private static async Task VerifyJobsNonRestreints(IReadOnlyList<string>? requiredJobIds)
    {
        var character = NewCharacter(jobId: null);
        var repository = new FakeCharacterRepository();
        var ability = NewAbility("ability", requiredJobIds: requiredJobIds);

        var result = await UseCase(repository, ability).ExecuteAsync(character, "ability", 1);

        result.Should().Be(EquipAbilityResult.Success);
        repository.SaveCount.Should().Be(1);
    }

    /// <summary>Une erreur de sauvegarde se propage après la mutation actuelle.</summary>
    [Fact]
    public async Task ExecuteAsync_ErreurSauvegarde_PropageApresMutation()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 1);
        var repository = new FakeCharacterRepository
        {
            SaveError = new InvalidOperationException("save"),
        };

        var act = () => UseCase(repository, NewAbility("ability"))
            .ExecuteAsync(character, "ability", 1);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("save");
        character.GetAbilityLevel("ability").Should().Be(1);
        repository.SaveCount.Should().Be(1);
    }

    private static DefaultEquipAbilityUseCase UseCase(
        FakeCharacterRepository repository, params Ability[] abilities)
        => new(repository, new FakeAbilityRepository(abilities), SheetFakes.Jobs);

    private static CharacterModel NewCharacter(
        RankKey rank = RankKey.Mentor, string? jobId = "job", int skillPoints = 10) => new()
    {
        RankKey = rank,
        JobId = jobId,
        SkillPoints = skillPoints,
    };

    private static Ability NewAbility(
        string id,
        AbilityCategory category = AbilityCategory.RoleDps,
        IReadOnlyList<string>? requiredJobIds = null,
        int startLevel = 1,
        int maxLevel = 3)
        => new(
            id,
            id,
            category,
            Enumerable.Range(1, maxLevel).Select(level => new AbilityLevel(level, "")).ToList(),
            requiredJobIds,
            StartLevel: startLevel);

    private static void AddAbility(CharacterModel character, string id, int level)
        => character.EquippedAbilities.Add(new EquippedAbility
        {
            AbilityId = id,
            Level = level,
        });

    private static void AddFreePoints(CharacterModel character, string id, int points)
        => character.Certifications.Add(new Certification
        {
            LinkedAbilityId = id,
            FreePoints = points,
        });
}
