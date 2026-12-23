using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Services;
using SceneLog.Windows;
using Xunit;

namespace SceneLog.Tests.Windows;

/// <summary>Tests de la logique pure de la fenêtre principale (lot 8.1).</summary>
public sealed class MainWindowModelTests
{
    private static Scene Scene(SceneStatus status, DateTimeOffset started, DateTimeOffset? ended = null, string title = "Scène", int entries = 0)
        => new()
        {
            Id = Guid.NewGuid(),
            Title = title,
            Status = status,
            StartedAt = started,
            EndedAt = ended,
            EntryCount = entries,
        };

    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);

    // ---------------------------------------------------------------- Dernière scène

    [Fact]
    public void LastFinishedScene_PlusRecenteTerminee()
    {
        var old = Scene(SceneStatus.Finished, T0, T0.AddHours(1), "Ancienne");
        var recent = Scene(SceneStatus.Finished, T0.AddDays(1), T0.AddDays(1).AddHours(2), "Récente");
        var recording = Scene(SceneStatus.Recording, T0.AddDays(2), null, "En cours");

        MainWindowModel.LastFinishedScene([old, recording, recent]).Should().BeSameAs(recent);
    }

    [Fact]
    public void LastFinishedScene_IgnoreLesScenesNonTerminees()
    {
        var recording = Scene(SceneStatus.Recording, T0);
        var paused = Scene(SceneStatus.Paused, T0.AddHours(1));

        MainWindowModel.LastFinishedScene([recording, paused]).Should().BeNull();
        MainWindowModel.LastFinishedScene([]).Should().BeNull();
    }

    [Fact]
    public void LastFinishedScene_SansEndedAt_UtiliseStartedAt()
    {
        var a = Scene(SceneStatus.Finished, T0, null, "A");
        var b = Scene(SceneStatus.Finished, T0.AddHours(3), null, "B");

        MainWindowModel.LastFinishedScene([a, b]).Should().BeSameAs(b);
    }

    // ---------------------------------------------------------------- Texte du bandeau

    [Fact]
    public void BannerText_EnCours_DureeTitreLignes()
    {
        var scene = Scene(SceneStatus.Recording, T0, title: "Titre", entries: 128);

        MainWindowModel.BannerText(RecorderState.Recording, scene, TimeSpan.FromSeconds(42))
            .Should().Be("00:42  Titre, 128 lignes");
    }

    [Fact]
    public void BannerText_UneSeuleLigne_Singulier()
    {
        var scene = Scene(SceneStatus.Recording, T0, title: "Titre", entries: 1);

        MainWindowModel.BannerText(RecorderState.Recording, scene, TimeSpan.FromSeconds(42))
            .Should().Be("00:42  Titre, 1 ligne");
    }

    [Fact]
    public void BannerText_EnPause_MentionPause()
    {
        var scene = Scene(SceneStatus.Paused, T0, title: "Titre", entries: 5);

        MainWindowModel.BannerText(RecorderState.Paused, scene, TimeSpan.FromSeconds(42))
            .Should().Be("En pause  Titre, 5 lignes");
    }

    [Fact]
    public void BannerText_PlusDuneHeure_FormatHeures()
    {
        var scene = Scene(SceneStatus.Recording, T0, title: "Longue", entries: 3);

        // 1 h 5 min 9 s : même format que l'indicateur DTR (« h:mm:ss »).
        MainWindowModel.BannerText(RecorderState.Recording, scene, new TimeSpan(1, 5, 9))
            .Should().Be("1:05:09  Longue, 3 lignes");
    }

    // ---------------------------------------------------------------- Pluriel (compteur)

    [Fact]
    public void CountLabel_Zero_Singulier()
    {
        // Règle française : « zéro ligne » reste au singulier.
        MainWindowModel.CountLabel(0, "ligne", "lignes").Should().Be("0 ligne");
        MainWindowModel.CountLabel(0, "message", "messages").Should().Be("0 message");
    }

    [Fact]
    public void CountLabel_Un_Singulier()
    {
        MainWindowModel.CountLabel(1, "ligne", "lignes").Should().Be("1 ligne");
        MainWindowModel.CountLabel(1, "message", "messages").Should().Be("1 message");
    }

    [Fact]
    public void CountLabel_Plusieurs_Pluriel()
    {
        MainWindowModel.CountLabel(2, "ligne", "lignes").Should().Be("2 lignes");
        MainWindowModel.CountLabel(24, "message", "messages").Should().Be("24 messages");
    }

    // ---------------------------------------------------------------- Durée partagée avec le DTR

    [Fact]
    public void Elapsed_MemeCalculQueLIndicateurDtr()
    {
        var clock = new Fakes.FakeTimeProvider(T0.AddMinutes(7));
        var scene = Scene(SceneStatus.Recording, T0);

        SceneLogFormat.Elapsed(scene, clock).Should().Be(TimeSpan.FromMinutes(7));
    }

    // ---------------------------------------------------------------- Coupe de texte

    [Fact]
    public void FitText_TientDansLaLargeur_Inchange()
    {
        MainWindowModel.FitText("court", 100f, _ => 50f).Should().Be("court");
    }

    [Fact]
    public void FitText_TropLong_CoupeAvecEllipse()
    {
        var result = MainWindowModel.FitText("un titre très long", 100f, t => t.Length * 10f);
        result.Should().EndWith("…");
        result.Length.Should().BeLessThan("un titre très long".Length);
        MainWindowModel.FitText(result, 100f, t => t.Length * 10f).Should().Be(result); // idempotent
    }

    [Fact]
    public void FitText_EmojiALaCoupe_PaireDeSubstitutionPreservee()
    {
        // 47 « a » + emoji (2 unités) + « xyz » : à 490 de large, la coupe binaire
        // tomberait entre les deux moitiés de l'emoji (48 unités + « … » = 490).
        var text = new string('a', 47) + "😀" + "xyz";
        var result = MainWindowModel.FitText(text, 490f, t => t.Length * 10f);
        result.Should().Be(new string('a', 47) + "…");
    }
}
