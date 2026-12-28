using FluentAssertions;
using Sts.Admin.ViewModels;
using Sts.Domain;
using Sts.Domain.Character;
using Xunit;

namespace Sts.Api.Tests.Admin;

/// <summary>Tests des certifications accordées depuis l'admin, sans interface.</summary>
public class CharactersViewModelTests
{
    private readonly FakeApi _api = new();

    /// <summary>Les listes suivent les règles : chaque genre propose ses traits ou ses armes.</summary>
    [Fact]
    public async Task Listes_SelonLeGenre()
    {
        var screen = await OpenAsync(new Character());

        screen.CertificationTargets.Select(target => target.Name).Should().Equal("Noble");
        screen.Certification.Kind = CertificationKind.Knowledge;
        screen.CertificationTargets.Select(target => target.Name).Should().Equal("Histoire", "Poisons");
        screen.Certification.Kind = CertificationKind.Weapon;
        screen.CertificationTargets.Select(target => target.Name).Should().Equal("Arc");
    }

    /// <summary>Une connaissance ajoutée est envoyée avec la fiche, et le formulaire se vide.</summary>
    [Fact]
    public async Task Ajout_EnvoyeAvecLaFiche()
    {
        var screen = await OpenAsync(new Character { Name = "Aldric" });
        screen.Certification.Kind = CertificationKind.Knowledge;
        screen.CertificationTargetId = "savoir_histoire";
        screen.Certification.Detail = "Eorzea";

        screen.AddCertification();
        screen.CertificationTargetId.Should().BeEmpty();
        await screen.SaveEditAsync();

        _api.Writes.Should().ContainSingle().Which.Body.Should()
            .Contain("Histoire (Eorzea)").And.Contain("savoir_histoire");
    }

    /// <summary>Les avoirs saisis partent avec la fiche.</summary>
    [Fact]
    public async Task Avoirs_EnvoyesAvecLaFiche()
    {
        var screen = await OpenAsync(new Character { Credits = 4 });
        screen.FormCredits.Should().Be(4);

        screen.FormCredits = 0;
        await screen.SaveEditAsync();

        _api.Writes.Should().ContainSingle().Which.Body.Should().Contain("\"companyCredits\":0");
    }

    /// <summary>Un identifiant enregistré s'affiche sous son nom ; un identifiant disparu reste lisible.</summary>
    [Fact]
    public async Task Noms_DepuisLesRegles()
    {
        var screen = await OpenAsync(new Character());

        screen.TargetName("noble").Should().Be("Noble");
        screen.TargetName("arc").Should().Be("Arc");
        screen.TargetName("disparu").Should().Be("disparu");
        screen.TargetName(null).Should().Be("—");
    }

    /// <summary>Les points dépensés suivent l'arme du job, le rang et les certifications en cours de saisie.</summary>
    [Fact]
    public async Task PointsDepenses_ArmeDuJobOfferte()
    {
        var screen = await OpenAsync(new Character
        {
            JobId = "barde",
            EquippedAbilities = [new() { AbilityId = "arc", Level = 3 }, new() { AbilityId = "lance", Level = 1 }],
        });

        screen.SpentPoints.Should().Be(2);
        screen.FormRank = RankKey.Veteran;
        screen.SpentPoints.Should().Be(1);
    }

    private async Task<CharactersViewModel> OpenAsync(Character character)
    {
        var screen = new CharactersViewModel(_api.Client);
        await screen.LoadAsync();
        screen.OpenEdit(character);
        return screen;
    }
}
