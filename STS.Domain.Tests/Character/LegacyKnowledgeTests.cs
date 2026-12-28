using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.Tests.Character.Fakes;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests de la conversion des quatre anciens traits de connaissance en sujets certifiés.</summary>
public class LegacyKnowledgeTests
{
    /// <summary>Chaque trait libère son emplacement et donne ses sujets.</summary>
    [Theory]
    [InlineData("connaissance_vie", "Médecine", "Biologie", "Poisons", "Faune", "Flore")]
    [InlineData("connaissance_technologie", "Utilisation de machines", "Réparations", "Modifications", "Crochetage", "Piratage magitek")]
    [InlineData("connaissance_monde", "Traditions & Légendes", "Administration", "Géographie", "Criminalité", "Politique")]
    [InlineData("connaissance_arcane", "Éthérologie", "Histoire", "Écoles de magie")]
    public void Convert_ChaqueTrait(string traitId, params string[] topics)
    {
        var character = new CharacterModel { EquippedTraitIds = ["pistolero", traitId, "polyvalence"] };

        LegacyKnowledge.Convert(character).Should().Equal(topics);

        character.EquippedTraitIds.Should().Equal("pistolero", "polyvalence");
        character.Certifications.Select(certification => certification.Name).Should().Equal(topics);
        character.Certifications.Should().OnlyContain(certification => certification.LinkedOriginTraitId != null);
    }

    /// <summary>Relancer la conversion ne change rien.</summary>
    [Fact]
    public void Convert_DeuxFois_NeChangeRien()
    {
        var character = new CharacterModel { EquippedTraitIds = ["connaissance_arcane", "connaissance_vie"] };
        LegacyKnowledge.Convert(character)!.Count.Should().Be(8);

        LegacyKnowledge.Convert(character).Should().BeNull();
        character.Certifications.Should().HaveCount(8);
    }

    /// <summary>Un sujet déjà certifié n'est pas donné deux fois, même limité à un sous-sujet.</summary>
    [Fact]
    public void Convert_SujetDejaCertifie_NEstPasRepete()
    {
        var character = new CharacterModel
        {
            EquippedTraitIds = ["connaissance_arcane"],
            Certifications = [new Certification { Name = "Histoire (Eorzea)", LinkedOriginTraitId = "savoir_histoire" }],
        };

        LegacyKnowledge.Convert(character).Should().Equal("Éthérologie", "Écoles de magie");
        character.Certifications.Should().HaveCount(3);
    }

    /// <summary>Le raccourci vers une ancienne action mène à la nouvelle, sans rien retirer à la version 25.5.</summary>
    [Fact]
    public void Convert_Raccourcis_AjouteLaNouvelleAction()
    {
        var character = new CharacterModel
        {
            QuickbarActionIds = ["attaque", "connaissance_vie", "connaissance_monde", "defense"],
        };

        LegacyKnowledge.Convert(character).Should().BeEmpty();
        character.QuickbarActionIds.Should()
            .Equal("attaque", "connaissance", "connaissance_vie", "connaissance_monde", "defense");
        LegacyKnowledge.Convert(character).Should().BeNull();
    }

    /// <summary>Une fiche sans ancien trait n'est pas touchée.</summary>
    [Fact]
    public void Convert_RienAConvertir_Null()
        => LegacyKnowledge.Convert(new CharacterModel { EquippedTraitIds = ["pistolero"] }).Should().BeNull();

    /// <summary>L'essai annonce ce qui changerait sans toucher aux fiches.</summary>
    [Fact]
    public async Task ConvertCharacters_Essai_NeToucheARien()
    {
        var (repository, useCase) = Repository();

        var converted = await useCase.ExecuteAsync(checkOnly: true);

        converted.Should().ContainSingle().Which.Name.Should().Be("Aldric");
        repository.SavedCharacter.Should().BeNull();
        repository.Characters[0].EquippedTraitIds.Should().Equal("connaissance_arcane");
        repository.Characters[0].Certifications.Should().BeEmpty();
    }

    /// <summary>La conversion n'enregistre que les fiches concernées.</summary>
    [Fact]
    public async Task ConvertCharacters_EnregistreLesFichesConcernees()
    {
        var (repository, useCase) = Repository();

        var converted = await useCase.ExecuteAsync(checkOnly: false);

        converted.Should().ContainSingle().Which.Topics.Should().Equal("Éthérologie", "Histoire", "Écoles de magie");
        repository.SavedCharacter!.Name.Should().Be("Aldric");
        (await useCase.ExecuteAsync(checkOnly: false)).Should().BeEmpty();
    }

    private static (FakeCharacterRepository Repository, IConvertCharactersUseCase UseCase) Repository()
    {
        var repository = new FakeCharacterRepository();
        repository.Characters.Add(new CharacterModel { Name = "Aldric", EquippedTraitIds = ["connaissance_arcane"] });
        repository.Characters.Add(new CharacterModel { Name = "Ysolde", EquippedTraitIds = ["pistolero"] });
        return (repository, new ConvertCharactersUseCase(repository));
    }
}
