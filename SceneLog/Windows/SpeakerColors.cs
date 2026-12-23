using SceneLog.Domain.Models;
using System;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Couleurs des personnes dans la fenêtre de lecture (lot 8.3) : huit couleurs
/// distinctes, lisibles sur le fond #131315 (contraste WCAG d'au moins 4,5 — vérifié
/// par les tests). Attribution selon la POSITION dans <see cref="Scene.Speakers"/>
/// (par <see cref="Speaker.Key"/>) : masquer quelqu'un ou filtrer un canal ne change
/// pas les couleurs des autres ; au-delà de 8 personnes, la palette cycle. Même
/// couleur dans la liste des lignes et dans le panneau d'options. Logique pure.
/// </summary>
public static class SpeakerColors
{
    /// <summary>Les huit couleurs de la palette (contrastées sur #131315).</summary>
    public static readonly Vector4[] Palette =
    [
        UiColors.FromHex(0xF44747), // rouge
        UiColors.FromHex(0xCE9178), // orange
        UiColors.FromHex(0xDCDCAA), // jaune
        UiColors.FromHex(0x6A9955), // vert
        UiColors.FromHex(0x4EC9B0), // turquoise
        UiColors.FromHex(0x9CDCFE), // bleu clair
        UiColors.FromHex(0xC586C0), // violet
        UiColors.FromHex(0xE8A0BF), // rose
    ];

    /// <summary>
    /// Couleur d'une personne : position dans Scene.Speakers modulo 8. Locuteur null :
    /// pas de couleur de personne (<see cref="UiColors.LabelText"/>). Personnage absent
    /// de Scene.Speakers (défensif) : repli stable dérivé de sa clé (FNV-1a sur les
    /// caractères — GetHashCode changerait à chaque lancement).
    /// </summary>
    public static Vector4 For(Scene scene, Speaker? speaker)
    {
        if (speaker is null)
            return UiColors.LabelText;

        var index = scene.Speakers.FindIndex(s => s.Key == speaker.Key);
        if (index < 0)
            index = (int)(StableHash(speaker.Key) % (uint)Palette.Length);
        return Palette[index % Palette.Length];
    }

    /// <summary>Hash stable (FNV-1a 32 bits sur les caractères) : identique à chaque lancement.</summary>
    private static uint StableHash(string text)
    {
        var hash = 2166136261u;
        foreach (var c in text)
            hash = (hash ^ c) * 16777619u;
        return hash;
    }

    /// <summary>Ratio de contraste WCAG entre deux couleurs (1 à 21).</summary>
    public static double ContrastRatio(Vector4 a, Vector4 b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        var lighter = Math.Max(la, lb);
        var darker = Math.Min(la, lb);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>Luminance relative WCAG d'une couleur (composantes 0..1).</summary>
    private static double RelativeLuminance(Vector4 c)
        => 0.2126 * Linearize(c.X) + 0.7152 * Linearize(c.Y) + 0.0722 * Linearize(c.Z);

    private static double Linearize(float component)
    {
        var c = component <= 0.03928f
            ? component / 12.92f
            : (float)Math.Pow((component + 0.055f) / 1.055f, 2.4f);
        return c;
    }
}
