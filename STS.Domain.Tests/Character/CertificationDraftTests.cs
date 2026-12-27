using FluentAssertions;
using Sts.Domain.Character;
using Xunit;

namespace Sts.Domain.Tests.Character;

/// <summary>Tests de la saisie d'une certification.</summary>
public class CertificationDraftTests
{
    private static readonly CertificationTarget Forester = new("forestier", "Forestier");
    private static readonly CertificationTarget History = new("savoir_histoire", "Histoire");
    private static readonly CertificationTarget Gun = new("arme_a_feu", "Arme à feu");

    /// <summary>Une connaissance prend le nom du sujet, avec le sous-sujet s'il y en a un.</summary>
    [Theory]
    [InlineData("", "Histoire")]
    [InlineData(" Eorzea ", "Histoire (Eorzea)")]
    public void Create_Connaissance_NomDuSujetEtDuSousSujet(string detail, string expected)
    {
        var draft = new CertificationDraft { Kind = CertificationKind.Knowledge, Topic = History, Detail = detail, Name = "oubli" };

        draft.CanAdd.Should().BeTrue();
        draft.Create().Should().BeEquivalentTo(
            new { Name = expected, LinkedOriginTraitId = "savoir_histoire", LinkedAbilityId = (string?)null, FreePoints = 0 });
    }

    /// <summary>Un sujet est obligatoire : un sous-sujet seul ne veut rien dire.</summary>
    [Fact]
    public void CanAdd_ConnaissanceSansSujet_Refusee()
    {
        var draft = new CertificationDraft { Kind = CertificationKind.Knowledge, Detail = "Eorzea" };

        draft.CanAdd.Should().BeFalse();
        draft.MissingReason.Should().Be("Choisissez un sujet.");
    }

    /// <summary>Une origine ou une arme prend son propre nom si aucun n'est saisi.</summary>
    [Theory]
    [InlineData(CertificationKind.Origin, "", "Forestier")]
    [InlineData(CertificationKind.Origin, " Enfant des bois ", "Enfant des bois")]
    [InlineData(CertificationKind.Weapon, " ", "Arme à feu")]
    public void Create_NomParDefaut(CertificationKind kind, string name, string expected)
        => new CertificationDraft { Kind = kind, Origin = Forester, Weapon = Gun, Name = name }
            .Create().Name.Should().Be(expected);

    /// <summary>Sans choix ni nom, il n'y a rien à ajouter. Un nom seul suffit.</summary>
    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("Certification libre", true)]
    public void CanAdd_ExigeUnChoixOuUnNom(string name, bool expected)
        => new CertificationDraft { Name = name }.CanAdd.Should().Be(expected);

    /// <summary>Les points vont à l'arme choisie, et à elle seule.</summary>
    [Fact]
    public void Create_PointsSeulementAvecUneArme()
    {
        var draft = new CertificationDraft { Kind = CertificationKind.Weapon, Name = "Tireur", FreePoints = 2 };
        draft.Create().FreePoints.Should().Be(0);

        draft.Weapon = Gun;
        draft.Create().Should().BeEquivalentTo(
            new { Name = "Tireur", LinkedOriginTraitId = (string?)null, LinkedAbilityId = "arme_a_feu", FreePoints = 2 });
    }

    /// <summary>Changer de genre oublie ce qui ne le concerne pas.</summary>
    [Fact]
    public void Create_NeGardeQueLeGenreChoisi()
        => new CertificationDraft { Kind = CertificationKind.Origin, Weapon = Gun, Topic = History, Origin = Forester }
            .Create().Should().BeEquivalentTo(
                new { LinkedOriginTraitId = "forestier", LinkedAbilityId = (string?)null, FreePoints = 0 });
}
