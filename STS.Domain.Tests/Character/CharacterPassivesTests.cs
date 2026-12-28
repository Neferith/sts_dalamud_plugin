using FluentAssertions;
using Sts.Domain;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests des passifs d'une fiche : trait d'origine choisi et traits certifiés.</summary>
public class CharacterPassivesTests
{
    /// <summary>Le trait choisi vient d'abord, puis chaque trait certifié, une seule fois.</summary>
    [Fact]
    public void GetPassiveTraitIds_ChoisiPuisCertifies_SansDoublon()
    {
        var character = new CharacterModel
        {
            OriginTraitId = "noble",
            Certifications = [Certified("forestier"), Certified("noble"), Certified(null), Certified("forestier")],
        };

        character.GetPassiveTraitIds().Should().Equal("noble", "forestier");
    }

    /// <summary>Une fiche vide n'a aucun passif.</summary>
    [Fact]
    public void GetPassiveTraitIds_FicheVide_Aucun()
        => new CharacterModel().GetPassiveTraitIds().Should().BeEmpty();

    /// <summary>Un autre trait d'origine peut être choisi si le choix actuel est vide ou déjà offert.</summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData("forestier", true)]
    [InlineData("noble", false)]
    public void CanChooseOriginTrait(string? chosen, bool expected)
        => new CharacterModel { OriginTraitId = chosen, Certifications = [Certified("forestier")] }
            .CanChooseOriginTrait().Should().Be(expected);

    private static Certification Certified(string? traitId) => new() { Name = "Certification", LinkedOriginTraitId = traitId };
}
