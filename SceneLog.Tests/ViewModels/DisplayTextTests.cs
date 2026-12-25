using FluentAssertions;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests des compteurs et de la coupe de texte communs.</summary>
public sealed class DisplayTextTests
{
    // ---------------------------------------------------------------- Pluriel (compteur)

    [Fact]
    public void CountLabel_Zero_Singulier()
    {
        // Règle française : « zéro ligne » reste au singulier.
        DisplayText.CountLabel(0, "ligne", "lignes").Should().Be("0 ligne");
        DisplayText.CountLabel(0, "message", "messages").Should().Be("0 message");
    }

    [Fact]
    public void CountLabel_Un_Singulier()
    {
        DisplayText.CountLabel(1, "ligne", "lignes").Should().Be("1 ligne");
        DisplayText.CountLabel(1, "message", "messages").Should().Be("1 message");
    }

    [Fact]
    public void CountLabel_Plusieurs_Pluriel()
    {
        DisplayText.CountLabel(2, "ligne", "lignes").Should().Be("2 lignes");
        DisplayText.CountLabel(24, "message", "messages").Should().Be("24 messages");
    }

    // ---------------------------------------------------------------- Coupe de texte

    [Fact]
    public void FitText_TientDansLaLargeur_Inchange()
    {
        DisplayText.FitText("court", 100f, _ => 50f).Should().Be("court");
    }

    [Fact]
    public void FitText_TropLong_CoupeAvecEllipse()
    {
        var result = DisplayText.FitText("un titre très long", 100f, t => t.Length * 10f);
        result.Should().EndWith("…");
        result.Length.Should().BeLessThan("un titre très long".Length);
        DisplayText.FitText(result, 100f, t => t.Length * 10f).Should().Be(result); // idempotent
    }

    [Fact]
    public void FitText_EmojiALaCoupe_PaireDeSubstitutionPreservee()
    {
        // 47 « a » + emoji (2 unités) + « xyz » : à 490 de large, la coupe binaire
        // tomberait entre les deux moitiés de l'emoji (48 unités + « … » = 490).
        var text = new string('a', 47) + "😀" + "xyz";
        var result = DisplayText.FitText(text, 490f, t => t.Length * 10f);
        result.Should().Be(new string('a', 47) + "…");
    }
}
