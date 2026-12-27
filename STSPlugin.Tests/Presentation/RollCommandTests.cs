using System.Linq;
using FluentAssertions;
using Sts.Domain;
using STSPlugin.Presentation;
using Xunit;
using static STSPlugin.Tests.Presentation.RollRules;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de « /sts roll », avec et sans précision.</summary>
public sealed class RollCommandTests
{
    private static readonly RollAction[] Actions =
    [
        Attack,
        Stealth,
        new() { Id = "attaque_melee", Name = "Attaque mêlée", Details = Roll("attaque", ("type_attaque", "melee")) },
        new() { Id = "coup rare", Name = "Coup rare", Contexts = ["attaque"] },
    ];

    /// <summary>L'identifiant est reconnu, le reste est la précision.</summary>
    [Theory]
    [InlineData("attaque", "attaque", "")]
    [InlineData("  attaque   à distance ", "attaque", "à distance")]
    [InlineData("attaque_melee", "attaque_melee", "")]
    [InlineData("coup rare magique", "coup rare", "magique")]
    public void Parse_SepareLActionDeLaPrecision(string arguments, string expectedId, string expectedPrecision)
    {
        var command = RollCommand.Parse(arguments, Actions);

        command.Action!.Id.Should().Be(expectedId);
        command.Precision.Should().Be(expectedPrecision);
    }

    /// <summary>Un identifiant inconnu ne lance rien, même s'il commence comme un autre.</summary>
    [Theory]
    [InlineData("attaques")]
    [InlineData("danse magique")]
    [InlineData("")]
    public void Parse_ActionInconnue(string arguments)
        => RollCommand.Parse(arguments, Actions).Action.Should().BeNull();

    /// <summary>La précision s'écrit sans accent, en partie, ou comme un identifiant.</summary>
    [Theory]
    [InlineData("mêlée", "Mêlée")]
    [InlineData("MELEE", "Mêlée")]
    [InlineData("a_distance", "À distance")]
    [InlineData("distance", "À distance")]
    [InlineData("mag", "Magique")]
    public void FindOption_ReconnaitLaPrecision(string precision, string expected)
        => RollCommand.FindOption(Choice(), precision)!.Label.Should().Be(expected);

    /// <summary>Une précision absente, inconnue ou ambiguë ne choisit pas à la place du joueur.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("lasso")]
    [InlineData("e")]
    public void FindOption_PrecisionInsuffisante(string precision)
        => RollCommand.FindOption(Choice(), precision).Should().BeNull();

    /// <summary>Le nom exact l'emporte sur les choix qui le contiennent.</summary>
    [Fact]
    public void FindOption_NomExactDabord()
    {
        var options = new[] { "Vie antérieure", "Vie" }
            .Select(label => new RollChoiceOption(label, Attack, "", TextTone.Muted, false)).ToList();

        RollCommand.FindOption(new RollChoice("Savoir", "Sujet", [], options), "vie")!.Label.Should().Be("Vie");
    }

    /// <summary>Le message liste les choix à écrire.</summary>
    [Fact]
    public void AskMessage_ListeLesChoix()
        => RollCommand.AskMessage(Attack, Choice())
            .Should().Be("Précisez le jet après « /sts roll attaque » : mêlée, à distance ou magique.");

    private static RollChoice Choice() => RollChoice.Create(Attack, Catalog, [], null)!;
}
