using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests de ce que montre une fiche : passifs, connaissances et autres certifications.</summary>
public class CharacterKnowledgeTests
{
    private static readonly TraitRepository Traits = new FakeTraits(
        new Trait("noble", "Noble", "", TraitCategory.Origine),
        new Trait("forestier", "Forestier", "", TraitCategory.Origine),
        new Trait("savoir_histoire", "Histoire", "", TraitCategory.Connaissance),
        new Trait("pistolero", "Pistolero", "", TraitCategory.Job));

    private static readonly CharacterModel Character = new()
    {
        OriginTraitId = "noble",
        Certifications =
        [
            new Certification { Name = "Histoire (Eorzea)", LinkedOriginTraitId = "savoir_histoire" },
            new Certification { Name = "Enfant des bois", LinkedOriginTraitId = "forestier" },
            new Certification { Name = "Histoire (Ilsabard)", LinkedOriginTraitId = "savoir_histoire" },
            new Certification { Name = "Tireur", LinkedAbilityId = "arme_a_feu", FreePoints = 1 },
            new Certification { Name = "Ancienne", LinkedOriginTraitId = "disparu" },
        ],
    };

    /// <summary>Les connaissances portent le nom de leur certification, sous-sujet compris.</summary>
    [Fact]
    public void GetKnowledge_NomsDesCertifications()
        => Character.GetKnowledge(Traits).Should().Equal("Histoire (Eorzea)", "Histoire (Ilsabard)");

    /// <summary>Elles ne sont répétées ni dans les passifs, ni dans les autres certifications.</summary>
    [Fact]
    public void GetPassivesEtCertifications_SansLesConnaissances()
    {
        Character.GetPassives(Traits).Should().Equal("noble", "forestier", "disparu");
        Character.GetOtherCertifications(Traits).Select(certification => certification.Name)
            .Should().Equal("Enfant des bois", "Tireur", "Ancienne");
    }

    /// <summary>Le sous-sujet s'écrit entre parenthèses, s'il y en a un.</summary>
    [Theory]
    [InlineData(null, "Histoire")]
    [InlineData("  ", "Histoire")]
    [InlineData(" Eorzea ", "Histoire (Eorzea)")]
    public void KnowledgeName_AjouteLeSousSujet(string? detail, string expected)
        => Certification.KnowledgeName("Histoire", detail).Should().Be(expected);

    /// <summary>Un trait d'origine ou une connaissance ne prend jamais d'emplacement.</summary>
    [Theory]
    [InlineData("noble", true)]
    [InlineData("savoir_histoire", true)]
    [InlineData("pistolero", false)]
    public void NeedsCertification(string traitId, bool expected)
        => Traits.GetById(traitId)!.NeedsCertification.Should().Be(expected);

    private sealed class FakeTraits(params Trait[] traits) : TraitRepository
    {
        public IReadOnlyList<Trait> GetAll() => traits;
        public Trait? GetById(string id) => traits.FirstOrDefault(trait => trait.Id == id);
        public IReadOnlyList<Trait> GetByCategory(TraitCategory category) => traits.Where(trait => trait.Category == category).ToList();
        public IReadOnlyList<Trait> GetByJobId(string? jobId) => [];
    }
}
