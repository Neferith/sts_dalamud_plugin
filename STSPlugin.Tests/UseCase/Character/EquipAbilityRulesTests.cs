using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace STSPlugin.Tests.UseCase.Character;

/// <summary>Tests directs des contrôles consultables des compétences.</summary>
public sealed class EquipAbilityRulesTests
{
    /// <summary>Une compétence absente rend AbilityNotFound.</summary>
    [Fact]
    public void Check_CompetenceNull_RetourneAbilityNotFound()
    {
        var result = EquipAbilityRules.Check(NewCharacter(), null, 1);

        result.Should().Be(EquipAbilityResult.AbilityNotFound);
    }

    /// <summary>Le contrôle de job actuel rend AbilityNotFound.</summary>
    [Fact]
    public void Check_JobIncompatible_RetourneAbilityNotFound()
    {
        var character = NewCharacter(jobId: "other");
        var ability = NewAbility("ability", requiredJobIds: ["required"]);

        var result = EquipAbilityRules.Check(character, ability, 1);

        result.Should().Be(EquipAbilityResult.AbilityNotFound);
    }

    /// <summary>Le niveau maximum actuel rend AlreadyMaxLevel.</summary>
    [Fact]
    public void Check_NiveauMaxAtteint_RetourneAlreadyMaxLevel()
    {
        var character = NewCharacter(RankKey.Novice);
        AddAbility(character, "ability", 3);

        var result = EquipAbilityRules.Check(character, NewAbility("ability"), 4);

        result.Should().Be(EquipAbilityResult.AlreadyMaxLevel);
    }

    /// <summary>Un niveau précédent manquant rend PreviousLevelRequired.</summary>
    [Fact]
    public void Check_NiveauPrecedentManquant_RetournePreviousLevelRequired()
    {
        var result = EquipAbilityRules.Check(
            NewCharacter(RankKey.Novice), NewAbility("ability"), 3);

        result.Should().Be(EquipAbilityResult.PreviousLevelRequired);
    }

    /// <summary>Un rang insuffisant rend RankTooLow.</summary>
    [Fact]
    public void Check_RangInsuffisant_RetourneRankTooLow()
    {
        var character = NewCharacter(RankKey.Novice);
        AddAbility(character, "ability", 2);

        var result = EquipAbilityRules.Check(character, NewAbility("ability"), 3);

        result.Should().Be(EquipAbilityResult.RankTooLow);
    }

    /// <summary>Le plafond de niveau 2 rend LevelCapReached.</summary>
    [Fact]
    public void Check_PlafondNiveau2_RetourneLevelCapReached()
    {
        var character = NewCharacter(RankKey.Novice, skillPoints: 0);
        AddAbility(character, "other", 2);
        AddAbility(character, "ability", 1);

        var result = EquipAbilityRules.Check(character, NewAbility("ability"), 2);

        result.Should().Be(EquipAbilityResult.LevelCapReached);
    }

    /// <summary>Le plafond de niveau 3 rend LevelCapReached.</summary>
    [Fact]
    public void Check_PlafondNiveau3_RetourneLevelCapReached()
    {
        var character = NewCharacter(RankKey.Veteran, skillPoints: 0);
        AddAbility(character, "other", 3);
        AddAbility(character, "ability", 2);

        var result = EquipAbilityRules.Check(character, NewAbility("ability"), 3);

        result.Should().Be(EquipAbilityResult.LevelCapReached);
    }

    /// <summary>Des points insuffisants rendent NotEnoughPoints.</summary>
    [Fact]
    public void Check_PointsInsuffisants_RetourneNotEnoughPoints()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 0);
        AddAbility(character, "ability", 1);

        var result = EquipAbilityRules.Check(character, NewAbility("ability"), 2);

        result.Should().Be(EquipAbilityResult.NotEnoughPoints);
    }

    /// <summary>Un équipement valide rend Success sans modifier la fiche.</summary>
    [Fact]
    public void Check_CompetenceValide_RetourneSuccessSansMutation()
    {
        var character = NewCharacter(RankKey.Mentor, skillPoints: 5);

        var result = EquipAbilityRules.Check(character, NewAbility("ability"), 1);

        result.Should().Be(EquipAbilityResult.Success);
        character.EquippedAbilities.Should().BeEmpty();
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
