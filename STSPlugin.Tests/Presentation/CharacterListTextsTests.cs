using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des textes de l'onglet Personnages.</summary>
public sealed class CharacterListTextsTests
{
    /// <summary>Vérifie l'origine annoncée des fiches.</summary>
    [Theory]
    [InlineData(true, "vivien", "Connecté : vivien")]
    [InlineData(true, null, "Connecté")]
    [InlineData(false, "vivien", "Fiches de ce PC")]
    public void Source_AnnonceLOrigineDesFiches(bool fromSite, string? username, string expected)
        => CharacterListTexts.Source(fromSite, username).Should().Be(expected);

    /// <summary>Vérifie le libellé du rechargement.</summary>
    [Theory]
    [InlineData(true, "Synchroniser")]
    [InlineData(false, "Recharger")]
    public void ReloadLabel_SuitLaSource(bool fromSite, string expected)
        => CharacterListTexts.ReloadLabel(fromSite).Should().Be(expected);

    /// <summary>Vérifie que la suppression sur le site est annoncée.</summary>
    [Theory]
    [InlineData(true, "La fiche est aussi supprimée du site. C'est définitif.")]
    [InlineData(false, "C'est définitif.")]
    public void DeleteWarning_AnnonceLaPortee(bool fromSite, string expected)
        => CharacterListTexts.DeleteWarning(fromSite).Should().Be(expected);
}
