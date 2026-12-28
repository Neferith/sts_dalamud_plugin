using System.Text.Json;
using FluentAssertions;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;
using Xunit;

namespace STS.Domain.Tests.Reference;

/// <summary>Tests du format des données de référence.</summary>
public class ReferenceJsonTests
{
    /// <summary>Écrire puis relire ne perd rien et reste lisible dans git.</summary>
    [Fact]
    public void Serialize_PuisParse_NePerdRien()
    {
        var json = ReferenceJson.Serialize(ReferenceTestData.Build());

        ReferenceJson.Parse(json).Should().BeEquivalentTo(ReferenceTestData.Build());
        json.Should().Contain("\"name\": \"À distance\"").And.NotContain("\r").And.NotContain("null").And.EndWith("}\n");
    }

    /// <summary>Un champ que le modèle ne connaît pas serait perdu en silence : il est refusé.</summary>
    [Fact]
    public void Parse_ChampInconnu_Refuse()
        => FluentActions.Invoking(() => ReferenceJson.Parse("""{ "jobs": [{ "id": "a", "name": "A", "arme": "arc" }] }"""))
            .Should().Throw<JsonException>().WithMessage("*arme*");

    /// <summary>Une liste nulle ferait échouer l'écriture en base.</summary>
    [Fact]
    public void Parse_ListeNulle_Refuse()
        => FluentActions.Invoking(() => ReferenceJson.Parse<ActionData>("""{ "id": "a", "name": "A", "requirements": null }"""))
            .Should().Throw<JsonException>();

    /// <summary>Les données sont complètes quand chaque liste a au moins un élément.</summary>
    [Fact]
    public void IsComplete_DemandeChaqueListe()
    {
        var data = ReferenceTestData.Build();
        data.IsComplete().Should().BeTrue();

        data.Actions.Clear();
        data.IsComplete().Should().BeFalse();
    }
}
