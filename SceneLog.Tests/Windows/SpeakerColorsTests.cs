using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Windows;
using Xunit;

namespace SceneLog.Tests.Windows;

/// <summary>
/// Tests des couleurs des personnes (lot 8.3) : huit couleurs distinctes, contraste
/// WCAG d'au moins 4,5 sur le fond de lecture #131315, attribution selon la position
/// dans Scene.Speakers (par Speaker.Key) — masquer ou filtrer ne change pas les
/// couleurs des autres, plus de 8 personnes cycle, locuteur inconnu stable.
/// </summary>
public sealed class SpeakerColorsTests
{
    private static Speaker S(string name, string world = "Ragnarok") => new(name, world);

    private static Scene SceneWith(params Speaker[] speakers)
        => new() { Speakers = speakers.ToList() };

    [Fact]
    public void Palette_HuitCouleursDistinctes()
    {
        SpeakerColors.Palette.Should().HaveCount(8);
        SpeakerColors.Palette.Distinct().Should().HaveCount(8);
    }

    [Fact]
    public void Palette_ContrasteDemiDouzeAuMoinsSurLeFondDeLecture()
    {
        foreach (var color in SpeakerColors.Palette)
        {
            SpeakerColors.ContrastRatio(color, UiColors.ReaderBackground)
                .Should().BeGreaterThanOrEqualTo(4.5,
                    $"la couleur {color} doit rester lisible sur #131315");
        }
    }

    [Fact]
    public void Attribution_SelonLaPositionDansSpeakers()
    {
        var a = S("Aria Volte");
        var b = S("Bruno Dag", "Lich");
        var c = S("Celine Moreau", "Cerberus");
        var scene = SceneWith(a, b, c);

        SpeakerColors.For(scene, a).Should().Be(SpeakerColors.Palette[0]);
        SpeakerColors.For(scene, b).Should().Be(SpeakerColors.Palette[1]);
        SpeakerColors.For(scene, c).Should().Be(SpeakerColors.Palette[2]);
    }

    [Fact]
    public void Attribution_StableQuandUnePersonneEstMasquee()
    {
        var a = S("Aria Volte");
        var b = S("Bruno Dag", "Lich");
        var c = S("Celine Moreau", "Cerberus");
        var scene = SceneWith(a, b, c);
        var beforeA = SpeakerColors.For(scene, a);
        var beforeC = SpeakerColors.For(scene, c);

        // Masquer Bruno à la lecture ne change PAS les couleurs des autres.
        scene.ExcludedSpeakers.Add(b.Key);

        SpeakerColors.For(scene, a).Should().Be(beforeA);
        SpeakerColors.For(scene, c).Should().Be(beforeC);
    }

    [Fact]
    public void Attribution_StableQuandUnCanalEstFiltre()
    {
        var a = S("Aria Volte");
        var b = S("Bruno Dag", "Lich");
        var scene = SceneWith(a, b);
        var before = SpeakerColors.For(scene, b);

        scene.ExcludedChannels.Add(SceneChannel.Party);

        SpeakerColors.For(scene, b).Should().Be(before);
    }

    [Fact]
    public void Attribution_PlusDeHuitPersonnes_Cycle()
    {
        var speakers = Enumerable.Range(1, 10).Select(i => S($"Personne{i}")).ToArray();
        var scene = SceneWith(speakers);

        SpeakerColors.For(scene, speakers[8]).Should().Be(SpeakerColors.Palette[0]);
        SpeakerColors.For(scene, speakers[9]).Should().Be(SpeakerColors.Palette[1]);
        // Et chaque attribution reste déterministe.
        SpeakerColors.For(scene, speakers[8]).Should().Be(SpeakerColors.For(scene, speakers[8]));
    }

    [Fact]
    public void Attribution_LocuteurInconnu_Stable()
    {
        var scene = SceneWith(S("Aria Volte"));
        var unknown = S("Inconnu", "Lich");

        var first = SpeakerColors.For(scene, unknown);
        SpeakerColors.For(scene, unknown).Should().Be(first);
    }

    [Fact]
    public void Attribution_RepliInconnu_HashStableVerrouille()
    {
        // Verrouille l'algorithme de repli (FNV-1a sur les caractères) : GetHashCode
        // changerait à chaque lancement, ce calcul doit donner le MÊME index toujours.
        // « Inconnu@Lich » → FNV-1a = 2644472913 → index 1.
        var scene = SceneWith(S("Aria Volte"));
        var unknown = S("Inconnu", "Lich");

        SpeakerColors.For(scene, unknown).Should().Be(SpeakerColors.Palette[1]);
    }

    [Fact]
    public void Attribution_LocuteurNull_PasDeCouleurDePersonne()
    {
        var scene = SceneWith(S("Aria Volte"));

        SpeakerColors.For(scene, null).Should().Be(UiColors.LabelText);
    }
}
