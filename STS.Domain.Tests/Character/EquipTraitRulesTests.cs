using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace STS.Domain.Tests.Character;

/// <summary>Tests des contrôles d'équipement d'un trait et de leurs explications.</summary>
public sealed class EquipTraitRulesTests
{
    private static readonly Trait Contact = NewTrait("contact", exclusiveGroup: "specialiste") with { Name = "Spécialiste du contact" };
    private static readonly Trait Distance = NewTrait("distance", exclusiveGroup: "specialiste") with { Name = "Spécialiste à distance" };

    /// <summary>Un trait absent rend TraitNotFound.</summary>
    [Fact]
    public void Check_TraitNull_RetourneTraitNotFound()
    {
        var result = EquipTraitRules.Check(NewCharacter(), null, new FakeTraits());

        result.Should().Be(EquipTraitResult.TraitNotFound);
    }

    /// <summary>Un trait déjà équipé rend AlreadyEquipped.</summary>
    [Fact]
    public void Check_DejaEquipe_RetourneAlreadyEquipped()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.Add("trait");

        var result = EquipTraitRules.Check(
            character, NewTrait("trait"), new FakeTraits(NewTrait("trait")));

        result.Should().Be(EquipTraitResult.AlreadyEquipped);
    }

    /// <summary>Un trait d'origine ou une connaissance s'obtient par certification, jamais par un emplacement.</summary>
    [Theory]
    [InlineData(TraitCategory.Origine)]
    [InlineData(TraitCategory.Connaissance)]
    public void Check_TraitCertifie_RetourneCertificationRequired(TraitCategory category)
    {
        var trait = NewTrait("trait") with { Category = category };

        EquipTraitRules.Check(NewCharacter(), trait, new FakeTraits(trait))
            .Should().Be(EquipTraitResult.CertificationRequired);
    }

    /// <summary>L'absence d'emplacement rend NoSlotAvailable.</summary>
    [Fact]
    public void Check_SansEmplacement_RetourneNoSlotAvailable()
    {
        var character = NewCharacter();
        character.EquippedTraitIds.AddRange(["a", "b"]);

        var result = EquipTraitRules.Check(
            character, NewTrait("trait"), new FakeTraits());

        result.Should().Be(EquipTraitResult.NoSlotAvailable);
    }

    /// <summary>Un job incompatible rend JobMismatch.</summary>
    [Fact]
    public void Check_JobIncompatible_RetourneJobMismatch()
    {
        var character = NewCharacter(jobId: "other");
        var trait = NewTrait("trait", requiredJobIds: ["required"]);

        var result = EquipTraitRules.Check(character, trait, new FakeTraits(trait));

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
            character, trait, new FakeTraits(other, trait));

        result.Should().Be(EquipTraitResult.ExclusivityConflict);
    }

    /// <summary>Un trait valide rend Success sans l'ajouter au personnage.</summary>
    [Fact]
    public void Check_TraitValide_RetourneSuccessSansMutation()
    {
        var character = NewCharacter();
        var trait = NewTrait("trait");

        var result = EquipTraitRules.Check(
            character, trait, new FakeTraits(trait));

        result.Should().Be(EquipTraitResult.Success);
        character.EquippedTraitIds.Should().BeEmpty();
    }

    /// <summary>Un trait d'une catégorie que cette version ne connaît pas n'est pas équipable.</summary>
    [Fact]
    public void Check_CategorieInconnue_RetourneTraitNotFound()
    {
        var trait = NewTrait("trait") with { Category = null };

        EquipTraitRules.Check(NewCharacter(), trait, new FakeTraits(trait)).Should().Be(EquipTraitResult.TraitNotFound);
    }

    /// <summary>Chaque refus a son explication.</summary>
    [Theory]
    [InlineData(EquipTraitResult.Success, null)]
    [InlineData(EquipTraitResult.NoSlotAvailable, "Tous les emplacements sont pris.")]
    [InlineData(EquipTraitResult.JobMismatch, "Réservé à un autre job.")]
    [InlineData(EquipTraitResult.AlreadyEquipped, "Déjà équipé.")]
    [InlineData(EquipTraitResult.CertificationRequired, "S'obtient par certification.")]
    [InlineData(EquipTraitResult.TraitNotFound, "Introuvable dans les règles chargées.")]
    public void Describe_ChaqueResultat(EquipTraitResult result, string? expected)
        => EquipTraitRules.Describe(result, NewCharacter(), Contact, new FakeTraits(Contact, Distance)).Should().Be(expected);

    /// <summary>L'incompatibilité nomme le trait déjà équipé.</summary>
    [Fact]
    public void FindProblem_Incompatible_NommeLAutreTrait()
    {
        var character = NewCharacter();
        character.RankKey = RankKey.Mentor;
        character.EquippedTraitIds = ["inconnu", "distance"];

        EquipTraitRules.FindProblem(character, Contact, new FakeTraits(Contact, Distance))
            .Should().Be("Incompatible avec Spécialiste à distance.");
    }

    /// <summary>Un trait sans job requis est ouvert à tous.</summary>
    [Fact]
    public void IsReservedToOthers_SelonLeJob()
    {
        NewTrait("libre").IsReservedToOthers("tank").Should().BeFalse();
        NewTrait("libre", requiredJobIds: []).IsReservedToOthers(null).Should().BeFalse();
        NewTrait("tank", requiredJobIds: ["tank", "guerrier"]).IsReservedToOthers("tank").Should().BeFalse();
        NewTrait("tank", requiredJobIds: ["tank"]).IsReservedToOthers("machiniste").Should().BeTrue();
        NewTrait("tank", requiredJobIds: ["tank"]).IsReservedToOthers(null).Should().BeTrue();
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

    private sealed class FakeTraits(params Trait[] traits) : TraitRepository
    {
        public IReadOnlyList<Trait> GetAll() => traits;
        public Trait? GetById(string id) => traits.FirstOrDefault(trait => trait.Id == id);
        public IReadOnlyList<Trait> GetByCategory(TraitCategory category) => [];
        public IReadOnlyList<Trait> GetByJobId(string? jobId) => [];
    }
}
