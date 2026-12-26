using FluentAssertions;
using STSPlugin.Presentation;
using System.Numerics;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des calculs de disposition des widgets.</summary>
public sealed class WidgetLayoutTests
{
    /// <summary>Vérifie la répartition uniforme de la largeur et des espacements.</summary>
    [Fact]
    public void SegmentedButtonWidth_RepartitLaLargeurDisponible()
    {
        WidgetLayout.SegmentedButtonWidth(300f, 3, 8f).Should().BeApproximately(94.66667f, 0.001f);
        WidgetLayout.SegmentedButtonWidth(10f, 3, 8f).Should().Be(0f);
    }

    /// <summary>Vérifie le passage à la ligne, à la limite exacte et au-delà.</summary>
    [Fact]
    public void FitsOnLine_CompteLEspacement()
    {
        WidgetLayout.FitsOnLine(100f, 92f, 8f, 200f).Should().BeTrue();
        WidgetLayout.FitsOnLine(100f, 93f, 8f, 200f).Should().BeFalse();
    }

    /// <summary>Vérifie la largeur totale d'une case avec son libellé.</summary>
    [Fact]
    public void ChoiceWidth_AjouteLaCaseLeLibelleEtEspacement()
    {
        WidgetLayout.ChoiceWidth(20f, 50f, 8f).Should().Be(78f);
    }

    /// <summary>Vérifie que les boutons sont réservés avant de donner la largeur au texte.</summary>
    [Fact]
    public void ItemTextWidth_ReserveLesBoutonsEtBorneAZero()
    {
        WidgetLayout.ItemTextWidth(300f, 100f, 8f).Should().Be(192f);
        WidgetLayout.ItemTextWidth(80f, 100f, 8f).Should().Be(0f);
    }

    /// <summary>Vérifie la mesure des boutons avec padding et des étiquettes sans padding.</summary>
    [Fact]
    public void MeasureLabelsWidth_AjouteLesComplementsEtEspacements()
    {
        var labels = new[] { "A", "Long" };
        WidgetLayout.MeasureLabelsWidth(labels, text => text.Length, 20f, 8f).Should().Be(53f);
        WidgetLayout.MeasureLabelsWidth(labels, text => text.Length, 0f, 8f).Should().Be(13f);
        WidgetLayout.MeasureLabelsWidth(Array.Empty<string>(), text => text.Length, 20f, 8f).Should().Be(0f);
    }

    /// <summary>Vérifie le ratio en paysage et en portrait, sans agrandir une petite image.</summary>
    [Fact]
    public void FitPortrait_PreserveLeRatioSansAgrandissement()
    {
        WidgetLayout.FitPortrait(200f, 100f, 96f, 96f).Should().Be(new Vector2(96f, 48f));
        WidgetLayout.FitPortrait(100f, 200f, 96f, 96f).Should().Be(new Vector2(48f, 96f));
        WidgetLayout.FitPortrait(48f, 24f, 96f, 96f).Should().Be(new Vector2(48f, 24f));
    }
}
