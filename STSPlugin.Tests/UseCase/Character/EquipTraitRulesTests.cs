using FluentAssertions;
using Sts.Domain;
using STSPlugin.CharacterUseCases;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace STSPlugin.Tests.UseCase.Character;

/// <summary>Tests directs des contrôles consultables des traits.</summary>
public sealed class EquipTraitRulesTests
{
    /// <summary>Un trait absent rend TraitNotFound.</summary>
    [Fact]
    public void Check_TraitNull_RetourneTraitNotFound()
    {
        var result = EquipTraitRules.Check(NewCharacter(), null, new FakeTraitRepository());

        result.Should().Be(EquipTraitResult.TraitNotFound);
    }

    /// <summary>Un trait déjà équipé rend AlreadyEquipped.</summary>
    [Fact]
    public void Check_DejaEquipe_RetourneAlreadyEquipped()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.Add("trait");

        var result = EquipTraitRules.Check(
            character, NewTrait("trait"), new FakeTraitRepository(NewTrait("trait")));

        result.Should().Be(EquipTraitResult.AlreadyEquipped);
    }

    /// <summary>Un trait d'origine ou une connaissance s'obtient par certification, jamais par un emplacement.</summary>
    [Theory]
    [InlineData(TraitCategory.Origine)]
    [InlineData(TraitCategory.Connaissance)]
    public void Check_TraitCertifie_RetourneCertificationRequired(TraitCategory category)
    {
        var trait = NewTrait("trait") with { Category = category };

        EquipTraitRules.Check(NewCharacter(), trait, new FakeTraitRepository(trait))
            .Should().Be(EquipTraitResult.CertificationRequired);
    }

    /// <summary>L'absence d'emplacement rend NoSlotAvailable.</summary>
    [Fact]
    public void Check_SansEmplacement_RetourneNoSlotAvailable()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.AddRange(["a", "b"]);

        var result = EquipTraitRules.Check(
            character, NewTrait("trait"), new FakeTraitRepository());

        result.Should().Be(EquipTraitResult.NoSlotAvailable);
    }

    /// <summary>Un job incompatible rend JobMismatch.</summary>
    [Fact]
    public void Check_JobIncompatible_RetourneJobMismatch()
    {
        var character = NewCharacter(jobId: "other");
        var trait = NewTrait("trait", requiredJobIds: ["required"]);

        var result = EquipTraitRules.Check(character, trait, new FakeTraitRepository(trait));

        result.Should().Be(EquipTraitResult.JobMismatch);
    }

    /// <summary>Un groupe exclusif déjà équipé rend ExclusivityConflict.</summary>
    [Fact]
    public void Check_GroupeExclusif_RetourneExclusivityConflict()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.Add("other");
        var other = NewTrait("other", exclusiveGroup: "group");
        var trait = NewTrait("trait", exclusiveGroup: "group");

        var result = EquipTraitRules.Check(
            character, trait, new FakeTraitRepository(other, trait));

        result.Should().Be(EquipTraitResult.ExclusivityConflict);
    }

    /// <summary>Un trait valide rend Success sans l'ajouter au personnage.</summary>
    [Fact]
    public void Check_TraitValide_RetourneSuccessSansMutation()
    {
        var character = NewCharacter();
        var trait = NewTrait("trait");

        var result = EquipTraitRules.Check(
            character, trait, new FakeTraitRepository(trait));

        result.Should().Be(EquipTraitResult.Success);
        character.EquippedTraitIds.Should().BeEmpty();
    }

    private static CharacterModel NewCharacter(string? jobId = "job") => new()
    {
        RankKey = RankKey.Novice,
        JobId = jobId,
    };

    private static Trait NewTrait(
        string id,
        IReadOnlyList<string>? requiredJobIds = null,
        string? exclusiveGroup = null)
        => new(id, id, "Description", TraitCategory.Job, requiredJobIds, exclusiveGroup);
}
