using FluentAssertions;
using STSPlugin.Presentation;
using System.Numerics;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de conversion des couleurs du thème.</summary>
public sealed class HexColorConverterTests
{
    /// <summary>Vérifie la conversion du fond de fenêtre en composantes opaques.</summary>
    [Fact]
    public void FromRgb_FondFenetre_ConvertitLesComposantes()
    {
        HexColorConverter.FromRgb(0x161D29).Should().Be(new Vector4(
            0x16 / 255f,
            0x1D / 255f,
            0x29 / 255f,
            1f));
    }
}
