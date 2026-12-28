using System.Linq;
using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de l'animation des dés en attente.</summary>
public sealed class WaitingWaveTests
{
    /// <summary>Vérifie que chaque dé s'allume à son tour, de gauche à droite.</summary>
    [Fact]
    public void Intensity_AllumeLesDesLUnApresLAutre()
    {
        var peaks = Enumerable.Range(0, 3)
            .Select(die => Enumerable.Range(0, 1200).MaxBy(ms => WaitingWave.Intensity(ms / 1000d, die)))
            .ToList();

        peaks.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        for (var die = 0; die < 3; die++)
            WaitingWave.Intensity(peaks[die] / 1000d, die).Should().BeApproximately(1f, 0.01f);
    }

    /// <summary>Vérifie que l'animation reste bornée, sans saut, même après des heures de jeu.</summary>
    [Theory]
    [InlineData(0d)]
    [InlineData(36_000d)]
    public void Intensity_ResteBorneeEtSansSaut(double start)
    {
        for (var die = 0; die < 3; die++)
        {
            var values = Enumerable.Range(0, 300).Select(frame => WaitingWave.Intensity(start + frame / 60d, die)).ToList();

            values.Should().OnlyContain(value => value >= 0f && value <= 1f);
            values.Zip(values.Skip(1), (a, b) => System.Math.Abs(a - b)).Max().Should().BeLessThan(0.12f);
        }
    }
}
