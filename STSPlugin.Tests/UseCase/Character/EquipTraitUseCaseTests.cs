using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.CharacterUseCases;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace STSPlugin.Tests.UseCase.Character;

/// <summary>Figer le comportement actuel de l'équipement des traits.</summary>
public sealed class EquipTraitUseCaseTests
{
    /// <summary>Un identifiant inconnu est refusé sans sauvegarde.</summary>
    [Fact]
    public async Task ExecuteAsync_TraitInconnu_RetourneTraitNotFound()
    {
        var character = NewCharacter();
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository).ExecuteAsync(character, "missing");

        result.Should().Be(EquipTraitResult.TraitNotFound);
        character.EquippedTraitIds.Should().BeEmpty();
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Un trait déjà dans les traits équipés est refusé.</summary>
    [Fact]
    public async Task ExecuteAsync_DejaEquipe_RetourneAlreadyEquipped()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.Add("trait");
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewTrait("trait")).ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.AlreadyEquipped);
        character.EquippedTraitIds.Should().Equal("trait");
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Le trait d'origine compte aussi comme déjà équipé.</summary>
    [Fact]
    public async Task ExecuteAsync_TraitOrigine_RetourneAlreadyEquipped()
    {
        var character = NewCharacter(originTraitId: "trait");
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewTrait("trait")).ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.AlreadyEquipped);
        character.EquippedTraitIds.Should().BeEmpty();
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Un personnage sans emplacement libre est refusé.</summary>
    [Fact]
    public async Task ExecuteAsync_EMplacementsPleins_RetourneNoSlotAvailable()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.AddRange(["a", "b"]);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewTrait("a"), NewTrait("b"), NewTrait("trait"))
            .ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.NoSlotAvailable);
        character.EquippedTraitIds.Should().Equal("a", "b");
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Un job absent ou différent est refusé pour un trait réservé.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("other")]
    public async Task ExecuteAsync_JobIncompatible_RetourneJobMismatch(string? jobId)
    {
        var character = NewCharacter(jobId: jobId);
        var repository = new FakeCharacterRepository();
        var trait = NewTrait("trait", requiredJobIds: ["required"]);

        var result = await UseCase(repository, trait).ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.JobMismatch);
        character.EquippedTraitIds.Should().BeEmpty();
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Un autre trait équipé du même groupe exclusif est refusé.</summary>
    [Fact]
    public async Task ExecuteAsync_GroupeExclusif_RetourneExclusivityConflict()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.Add("other");
        var repository = new FakeCharacterRepository();

        var result = await UseCase(
            repository,
            NewTrait("other", exclusiveGroup: "group"),
            NewTrait("trait", exclusiveGroup: "group"))
            .ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.ExclusivityConflict);
        character.EquippedTraitIds.Should().Equal("other");
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Un trait valide est ajouté puis sauvegardé une fois.</summary>
    [Fact]
    public async Task ExecuteAsync_TraitValide_AjouteEtSauvegarde()
    {
        var character = NewCharacter();
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewTrait("trait")).ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.Success);
        character.EquippedTraitIds.Should().Equal("trait");
        repository.SaveCount.Should().Be(1);
        repository.SavedCharacter.Should().BeSameAs(character);
    }

    /// <summary>L'origine ne participe pas au contrôle d'exclusivité actuel.</summary>
    [Fact]
    public async Task ExecuteAsync_ExclusiviteSurOrigine_IgnoreLeConflit()
    {
        var character = NewCharacter(originTraitId: "origin");
        var repository = new FakeCharacterRepository();

        var result = await UseCase(
            repository,
            NewTrait("origin", exclusiveGroup: "group"),
            NewTrait("trait", exclusiveGroup: "group"))
            .ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.Success);
        character.EquippedTraitIds.Should().Equal("trait");
        repository.SaveCount.Should().Be(1);
    }

    /// <summary>Un identifiant équipé inconnu est ignoré par le contrôle d'exclusivité.</summary>
    [Fact]
    public async Task ExecuteAsync_IdEquipeInconnu_IgnoreLeConflit()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.Add("missing");
        var repository = new FakeCharacterRepository();

        var result = await UseCase(repository, NewTrait("trait", exclusiveGroup: "group"))
            .ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.Success);
        character.EquippedTraitIds.Should().Equal("missing", "trait");
        repository.SaveCount.Should().Be(1);
    }

    /// <summary>AlreadyEquipped précède tous les autres contrôles.</summary>
    [Fact]
    public async Task ExecuteAsync_CumulDeRefus_AlreadyEquippedEstPrioritaire()
    {
        var character = NewCharacter(jobId: "other");
        character.EquippedTraitIds.AddRange(["trait", "other"]);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(
            repository,
            NewTrait("trait", requiredJobIds: ["required"], exclusiveGroup: "group"),
            NewTrait("other", exclusiveGroup: "group"))
            .ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.AlreadyEquipped);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>NoSlotAvailable précède le contrôle de job.</summary>
    [Fact]
    public async Task ExecuteAsync_PleinEtMauvaisJob_NoSlotEstPrioritaire()
    {
        var character = NewCharacter(jobId: "other");
        character.EquippedTraitIds.AddRange(["a", "b"]);
        var repository = new FakeCharacterRepository();

        var result = await UseCase(
            repository,
            NewTrait("a"),
            NewTrait("b"),
            NewTrait("trait", requiredJobIds: ["required"]))
            .ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.NoSlotAvailable);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>JobMismatch précède le contrôle d'exclusivité.</summary>
    [Fact]
    public async Task ExecuteAsync_MauvaisJobEtConflit_JobMismatchEstPrioritaire()
    {
        var character = NewCharacter(jobId: "other");
        character.EquippedTraitIds.Add("other");
        var repository = new FakeCharacterRepository();

        var result = await UseCase(
            repository,
            NewTrait("other", exclusiveGroup: "group"),
            NewTrait("trait", requiredJobIds: ["required"], exclusiveGroup: "group"))
            .ExecuteAsync(character, "trait");

        result.Should().Be(EquipTraitResult.JobMismatch);
        repository.SaveCount.Should().Be(0);
    }

    /// <summary>Une erreur de sauvegarde propagation après l'ajout actuel du trait.</summary>
    [Fact]
    public async Task ExecuteAsync_ErreurSauvegarde_PropageApresMutation()
    {
        var character = NewCharacter();
        var repository = new FakeCharacterRepository
        {
            SaveError = new InvalidOperationException("save"),
        };

        var act = () => UseCase(repository, NewTrait("trait")).ExecuteAsync(character, "trait");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("save");
        character.EquippedTraitIds.Should().Equal("trait");
        repository.SaveCount.Should().Be(1);
    }

    private static DefaultEquipTraitUseCase UseCase(
        FakeCharacterRepository repository, params Trait[] traits)
        => new(repository, new FakeTraitRepository(traits));

    private static CharacterModel NewCharacter(
        string? jobId = "job", string? originTraitId = null) => new()
    {
        RankKey = RankKey.Novice,
        JobId = jobId,
        OriginTraitId = originTraitId,
    };

    private static Trait NewTrait(
        string id,
        IReadOnlyList<string>? requiredJobIds = null,
        string? exclusiveGroup = null)
        => new(id, id, "Description", TraitCategory.Job, requiredJobIds, exclusiveGroup);
}
