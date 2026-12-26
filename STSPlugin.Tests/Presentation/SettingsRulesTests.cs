using System;
using FluentAssertions;
using Sts.Domain.DataSource;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des règles de l'écran Réglages.</summary>
public sealed class SettingsRulesTests
{
    private static readonly Guid Active = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    /// <summary>Vérifie la provenance annoncée, qui ne prétend jamais venir du site à tort.</summary>
    [Theory]
    [InlineData(true, DataOrigin.Remote, "Règles du site", TextTone.Success)]
    [InlineData(true, DataOrigin.DiskCache, "Site injoignable : dernière copie", TextTone.Warning)]
    [InlineData(true, DataOrigin.Bundled, "Site injoignable : règles livrées avec le plugin", TextTone.Warning)]
    [InlineData(false, DataOrigin.Bundled, "Règles livrées avec le plugin", TextTone.Muted)]
    [InlineData(true, null, "Règles non chargées", TextTone.Muted)]
    public void Describe_AnnonceLaProvenance(bool usesSite, DataOrigin? origin, string text, TextTone tone)
        => RulesStatus.Describe(usesSite, origin).Should().Be((text, tone));

    /// <summary>Vérifie qu'un personnage disparu de la liste demandée est oublié.</summary>
    [Fact]
    public void ShouldForget_FicheDisparue_Oublie()
        => ActiveCharacterRules.ShouldForget(Active, [Other], isFallback: false).Should().BeTrue();

    /// <summary>Vérifie qu'une connexion ratée ne fait pas oublier le personnage.</summary>
    [Fact]
    public void ShouldForget_ConnexionRatee_Garde()
        => ActiveCharacterRules.ShouldForget(Active, [Other], isFallback: true).Should().BeFalse();

    /// <summary>Vérifie qu'un personnage présent ou absent des réglages ne change rien.</summary>
    [Fact]
    public void ShouldForget_FichePresenteOuAucunActif_Garde()
    {
        ActiveCharacterRules.ShouldForget(Active, [Other, Active], isFallback: false).Should().BeFalse();
        ActiveCharacterRules.ShouldForget(null, [Other], isFallback: false).Should().BeFalse();
    }

    /// <summary>Vérifie le canal retrouvé et sa commande.</summary>
    [Theory]
    [InlineData("party", "Équipe", "/party")]
    [InlineData("", "Canal en cours", "")]
    [InlineData("cwls7", "/cwls7", "/cwls7")]
    public void Find_RetrouveLeCanal(string command, string label, string hint)
    {
        var channel = ChatChannels.Find(command);

        channel.Label.Should().Be(label);
        channel.Hint.Should().Be(hint);
        channel.Command.Should().Be(command);
    }
}
