using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Sts.Domain;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de la préparation d'un nouvel event.</summary>
public sealed class NewEventDraftTests
{
    private static readonly ActionCatalog Catalog = RollRules.Catalog with
    {
        Characteristics =
        [
            .. RollRules.Catalog.Characteristics,
            new("milieu", "Milieu", [new("foret", "Forestier"), new("mer", "Maritime")], PerEvent: true),
        ],
    };

    private static readonly Trait Forester = new("forestier", "Forestier", "", TraitCategory.Origine, Effects:
    [
        new TraitEffect(TraitEffectType.BonusRerolls, 1, When: new ActionCondition(
            null, new Dictionary<string, string> { ["milieu"] = "foret" })),
    ]);

    /// <summary>Seules les caractéristiques d'event sont demandées, sans rien choisir d'avance.</summary>
    [Fact]
    public void Choices_CaracteristiquesDEvent_AucunParDefaut()
    {
        var draft = Draft(Forester);

        var choice = draft.Choices.Should().ContainSingle().Subject;
        choice.Name.Should().Be("Milieu");
        choice.Options.Select(option => option.Label).Should().Equal("Aucun", "Forestier", "Maritime");
        choice.SelectedLabel.Should().Be("Aucun");
        draft.Values.Should().BeEmpty();
    }

    /// <summary>Le choix annonce les rerolls, et le trait qui en ajoute.</summary>
    [Theory]
    [InlineData(null, "Vos rerolls repassent à 2")]
    [InlineData("mer", "Vos rerolls repassent à 2")]
    [InlineData("foret", "Vos rerolls repassent à 3 (+1 Forestier)")]
    public void Detail_AnnonceLesRerolls(string? value, string expected)
    {
        var draft = Draft(Forester);

        draft.Select("milieu", value);

        draft.Detail.Should().StartWith(expected + " et le jet affiché s'efface.");
    }

    /// <summary>Un trait permanent compte, sans être attribué au milieu.</summary>
    [Fact]
    public void Detail_TraitPermanent_NEstPasAttribueAuMilieu()
    {
        var draft = Draft(RollRules.Versatile, Forester);

        draft.Select("milieu", "foret");

        draft.Detail.Should().StartWith("Vos rerolls repassent à 4 (+1 Forestier) et");
    }

    /// <summary>Un choix se change et s'enlève.</summary>
    [Fact]
    public void Select_ChangeEtEnleve()
    {
        var draft = Draft();

        draft.Select("milieu", "mer");
        draft.Values.Should().Equal(new Dictionary<string, string> { ["milieu"] = "mer" });
        draft.Choices[0].SelectedLabel.Should().Be("Maritime");

        draft.Select("milieu", null);
        draft.Values.Should().BeEmpty();
    }

    private static NewEventDraft Draft(params Trait[] traits) => new(Catalog, Rank.Get(RankKey.Veteran), traits);
}
