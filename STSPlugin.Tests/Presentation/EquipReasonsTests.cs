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

    private static Trait NewTrait(string id, string name, string group)
        => new(id, name, "", TraitCategory.RoleDps, ExclusiveGroup: group);
}
