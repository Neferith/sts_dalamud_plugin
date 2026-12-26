using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du résumé d'un personnage.</summary>
public sealed class CharacterSummaryTests
{
    /// <summary>Vérifie le résumé avec et sans job.</summary>
    [Theory]
    [InlineData("Vétéran", "Machiniste", "Vétéran, Machiniste")]
    [InlineData("Novice", null, "Novice, sans job")]
    public void WithJob_AvecOuSansJob(string rank, string? job, string expected)
        => CharacterSummary.WithJob(rank, job).Should().Be(expected);
}
