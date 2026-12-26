using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du modèle de jauge de niveau.</summary>
public sealed class LevelGaugeModelTests
{
    /// <summary>Vérifie les segments vides, partiels, pleins et l'absence de niveau.</summary>
    [Fact]
    public void GetSegments_DistingueSegmentsPleinsEtVides()
    {
        LevelGaugeModel.GetSegments(0, 3).Should().Equal(false, false, false);
        LevelGaugeModel.GetSegments(2, 3).Should().Equal(true, true, false);
        LevelGaugeModel.GetSegments(3, 3).Should().Equal(true, true, true);
        LevelGaugeModel.GetSegments(0, 0).Should().BeEmpty();
    }

    /// <summary>Vérifie le texte exact de l'infobulle.</summary>
    [Fact]
    public void GetTooltip_Niveau2Sur3_RetourneLeTexteDuPlan()
    {
        LevelGaugeModel.GetTooltip(2, 3).Should().Be("Niveau 2 sur 3");
    }
}
