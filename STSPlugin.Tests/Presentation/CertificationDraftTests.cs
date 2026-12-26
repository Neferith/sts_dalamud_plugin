using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de la saisie d'une certification.</summary>
public sealed class CertificationDraftTests
{
    /// <summary>Le nom est obligatoire.</summary>
    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("Machiniste", true)]
    public void CanAdd_ExigeUnNom(string name, bool expected)
        => new CertificationDraft { Name = name }.CanAdd.Should().Be(expected);

    /// <summary>Les points ne comptent que si une arme est choisie.</summary>
    [Fact]
    public void GrantedPoints_SeulementAvecUneArme()
    {
        var draft = new CertificationDraft { FreePoints = 2 };
        draft.GrantedPoints.Should().Be(0);

        draft.WeaponAbilityId = "arme_a_feu";
        draft.GrantedPoints.Should().Be(2);
    }
}
