using System.Linq;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Fige le texte écrit dans le chat, reconnu par SceneLog.</summary>
public sealed class RollMessageTests
{
    /// <summary>Jet libre, au singulier, au pluriel et en échec.</summary>
    [Theory]
    [InlineData(new[] { 1, 2, 3 }, "[STS] Vétéran · (1 · 2 · 3) · palier 5+ → Échec total")]
    [InlineData(new[] { 1, 2, 7 }, "[STS] Vétéran · (1 · 2 · 7) · palier 5+ → 1 succès")]
    [InlineData(new[] { 10, 2, 7 }, "[STS] Vétéran · (0 · 2 · 7) · palier 5+ → 2 succès")]
    public void Build_JetLibre(int[] dice, string expected)
        => RollMessage.Build("Vétéran", 0, Result(dice)).Should().Be(expected);

    /// <summary>Modificateur du MJ, positif et négatif.</summary>
    [Theory]
    [InlineData(1, "[STS] Vétéran modif +1 · (1 · 2 · 7) · palier 5+ → 1 succès")]
    [InlineData(-2, "[STS] Vétéran modif -2 · (1 · 2 · 7) · palier 5+ → 1 succès")]
    public void Build_AvecModificateur(int modifier, string expected)
        => RollMessage.Build("Vétéran", modifier, Result([1, 2, 7])).Should().Be(expected);

    /// <summary>Action avec bonus et malus de traits.</summary>
    [Fact]
    public void Build_ActionEtTraits()
    {
        var bonus = new AppliedTraitEffects(2, 0, 0, null, ["Spécialiste à distance", "Pistolero"], []);
        var both = new AppliedTraitEffects(1, 1, 0, null, ["Pistolero"], ["Polyviolence"]);

        RollMessage.Build("Vétéran", 0, Result([7, 3, 10], bonus, "Attaque à distance")).Should().Be(
            "[STS] Vétéran [Attaque à distance] · (7 · 3 · 0) · palier 5+ · +2 (Spécialiste à distance, Pistolero) → 4 succès");
        RollMessage.Build("Novice", 1, Result([7, 3, 1], both, "Défense")).Should().Be(
            "[STS] Novice [Défense] modif +1 · (7 · 3 · 1) · palier 5+ · +1 (Pistolero) -1 (Polyviolence) → 1 succès");
    }

    /// <summary>Le bonus saisi et le dé de remplacement se lisent dans le chat, avec le même début.</summary>
    [Fact]
    public void Build_BonusEtDeDeRemplacement()
    {
        RollMessage.Build("Vétéran", 0, Result([7, 3, 1]) with { SuccessBonus = 2 })
            .Should().Be("[STS] Vétéran · (7 · 3 · 1) · palier 5+ · bonus +2 → 3 succès");
        RollMessage.Build("Vétéran", 1, Result([1, 3, 1], action: "Attaque") with { Replacement = new("Parieur", 3, 1) })
            .Should().Be("[STS] Vétéran [Attaque] · dé 3 (Parieur) : 1 → 1 succès");
    }

    /// <summary>Le type choisi suit le nom de l'action ; le début, que SceneLog reconnaît, ne change pas.</summary>
    [Fact]
    public void Build_TypeDAttaqueChoisi()
        => RollMessage.Build("Vétéran", 0, Result([7, 3, 1], action: "Attaque · À distance"))
            .Should().Be("[STS] Vétéran [Attaque · À distance] · (7 · 3 · 1) · palier 5+ → 1 succès");

    /// <summary>L'aperçu montre le dernier jet, sinon un exemple fixe.</summary>
    [Fact]
    public void Preview_DernierJetOuExemple()
    {
        RollMessage.Preview("Novice", 1, Result([1, 2, 7]))
            .Should().Be("[STS] Novice modif +1 · (1 · 2 · 7) · palier 5+ → 1 succès");
        RollMessage.Preview("Novice", 1, null).Should().Be(
            "[STS] Vétéran [Attaque à distance] · (7 · 3 · 0) · palier 5+ · +2 (Spécialiste à distance, Pistolero) → 4 succès");
    }

    private static RollResult Result(int[] dice, AppliedTraitEffects? effects = null, string? action = null)
        => new(
            new DiceSet(dice),
            null,
            dice.Count(value => value >= 5),
            5,
            effects ?? AppliedTraitEffects.None,
            action is null ? null : new RollAction { Id = "action", Name = action });
}
