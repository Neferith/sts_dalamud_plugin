using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Couleurs communes de l'interface (lot 8) : UNE seule classe pour toutes les
/// fenêtres. Les tailles, elles, sont multipliées par ImGuiHelpers.GlobalScale
/// au point d'usage.
/// </summary>
public static class UiColors
{
    /// <summary>Rouge des erreurs (#FF9095, lisible sur fond sombre).</summary>
    public static readonly Vector4 Error = FromHex(0xFF9095);

    /// <summary>Bouton principal rouge foncé (#9B2C31), un seul par écran.</summary>
    public static readonly Vector4 MainButton = FromHex(0x9B2C31);

    /// <summary>Bouton principal survolé.</summary>
    public static readonly Vector4 MainButtonHovered = FromHex(0xB43A40);

    /// <summary>Bouton principal actif.</summary>
    public static readonly Vector4 MainButtonActive = FromHex(0x7E2226);

    /// <summary>Texte de l'onglet actif (blanc).</summary>
    public static readonly Vector4 TabActiveText = new(1f, 1f, 1f, 1f);

    /// <summary>Fond des onglets au survol (#2A2A2E).</summary>
    public static readonly Vector4 TabHoveredBackground = FromHex(0x2A2A2E);

    /// <summary>Trait sous l'onglet actif (#D1494F).</summary>
    public static readonly Vector4 TabUnderline = FromHex(0xD1494F);

    /// <summary>Libellés de formulaire et texte des onglets inactifs (#B9B9C2).</summary>
    public static readonly Vector4 LabelText = FromHex(0xB9B9C2);

    /// <summary>Titre de scène dans le tableau (blanc).</summary>
    public static readonly Vector4 CellTitleText = FromHex(0xFFFFFF);

    /// <summary>Date et lieu dans le tableau (#C9C9D1).</summary>
    public static readonly Vector4 CellDimText = FromHex(0xC9C9D1);

    /// <summary>Fond d'une scène interrompue (#3A2C10).</summary>
    public static readonly Vector4 InterruptedBackground = FromHex(0x3A2C10);

    /// <summary>Texte d'une scène interrompue (#FFDF9B).</summary>
    public static readonly Vector4 InterruptedText = FromHex(0xFFDF9B);

    /// <summary>Point du bandeau quand la scène enregistre.</summary>
    public static readonly Vector4 RecordingDot = FromHex(0xE04B4B);

    /// <summary>Marque « Copié » d'un bloc Discord (#7EE2B8).</summary>
    public static readonly Vector4 CopiedGreen = FromHex(0x7EE2B8);

    /// <summary>Point du bandeau quand la scène est en pause (gris).</summary>
    public static readonly Vector4 PausedDot = new(0.55f, 0.55f, 0.55f, 1f);

    /// <summary>Texte des actions dangereuses (Supprimer), même rouge clair que l'erreur.</summary>
    public static readonly Vector4 DangerText = FromHex(0xFF9095);

    /// <summary>Fond du bandeau de la scène en cours (#2B1416, rouge très sombre).</summary>
    public static readonly Vector4 BannerBackground = FromHex(0x2B1416);

    /// <summary>Fond des colonnes de participants (#1B1B1E).</summary>
    public static readonly Vector4 ColumnBackground = FromHex(0x1B1B1E);

    /// <summary>Fond du bouton de source actif (#5B5B64).</summary>
    public static readonly Vector4 SourceActiveBackground = FromHex(0x5B5B64);

    /// <summary>Fond de la fenêtre de lecture (#131315) — référence des contrastes des couleurs de personnes.</summary>
    public static readonly Vector4 ReaderBackground = FromHex(0x131315);

    /// <summary>Fond d'une ligne au survol ou menu ouvert (#2C2C31).</summary>
    public static readonly Vector4 RowHoverBackground = FromHex(0x2C2C31);

    /// <summary>Convertit un RGB 0xRRGGBB en Vector4 opaque.</summary>
    public static Vector4 FromHex(uint rgb)
        => new(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            1f);
}
