using FluentAssertions;
using STSPlugin.Presentation;
using System.Numerics;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des mesures pures des widgets.</summary>
public sealed class WidgetMetricsTests
{
    /// <summary>Vérifie la mise à l'échelle à 150 % d'une mesure et de dimensions.</summary>
    [Fact]
    public void Scale_AEchelle150_MultiplieLesMesures()
    {
        WidgetMetrics.Scale(14f, 1.5f).Should().Be(21f);
        WidgetMetrics.Scale(new Vector2(14f, 8f), 1.5f).Should().Be(new Vector2(21f, 12f));
    }

    /// <summary>Vérifie le centrage avec des dimensions impaires et un contenu plus large.</summary>
    [Fact]
    public void CenteredOffset_CentreLeContenuDansLesDeuxDimensions()
    {
        WidgetMetrics.CenteredOffset(new Vector2(56f, 56f), new Vector2(20f, 10f))
            .Should().Be(new Vector2(18f, 23f));
        WidgetMetrics.CenteredOffset(new Vector2(20f, 20f), new Vector2(30f, 10f))
            .Should().Be(new Vector2(-5f, 5f));
    }
}
