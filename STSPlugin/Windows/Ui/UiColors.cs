using STSPlugin.Presentation;
using System.Numerics;

namespace STSPlugin.Windows.Ui;

/// <summary>Définit les couleurs partagées par les fenêtres et les widgets STS.</summary>
public static class UiColors
{
    /// <summary>Fond des fenêtres et des popups (#161D29).</summary>
    public static readonly Vector4 WindowBackground = FromRgb(0x161D29);

    /// <summary>Fond des barres de titre (#1C2535).</summary>
    public static readonly Vector4 TitleBackground = FromRgb(0x1C2535);

    /// <summary>Fond des cartes (#202D3F).</summary>
    public static readonly Vector4 CardBackground = FromRgb(0x202D3F);

    /// <summary>Fond des champs (#0F151F).</summary>
    public static readonly Vector4 FieldBackground = FromRgb(0x0F151F);

    /// <summary>Fond normal des boutons (#2B3C52).</summary>
    public static readonly Vector4 Button = FromRgb(0x2B3C52);

    /// <summary>Fond des boutons survolés (#38506B).</summary>
    public static readonly Vector4 ButtonHovered = FromRgb(0x38506B);

    /// <summary>Fond des boutons actifs (#415870).</summary>
    public static readonly Vector4 ButtonActive = FromRgb(0x415870);

    /// <summary>Fond des boutons désactivés (#253449).</summary>
    public static readonly Vector4 DisabledButton = FromRgb(0x253449);

    /// <summary>Fond des boutons principaux et des choix actifs (#1F6E73).</summary>
    public static readonly Vector4 PrimaryButton = FromRgb(0x1F6E73);

    /// <summary>Fond des boutons principaux survolés (#288187).</summary>
    public static readonly Vector4 PrimaryButtonHovered = FromRgb(0x288187);

    /// <summary>Fond des boutons principaux actifs (#195A5E).</summary>
    public static readonly Vector4 PrimaryButtonActive = FromRgb(0x195A5E);

    /// <summary>Fond des boutons destructeurs (#9B2C31).</summary>
    public static readonly Vector4 DestructiveButton = FromRgb(0x9B2C31);

    /// <summary>Fond des boutons destructeurs survolés (#B43A40).</summary>
    public static readonly Vector4 DestructiveButtonHovered = FromRgb(0xB43A40);

    /// <summary>Fond des boutons destructeurs actifs (#7E2226).</summary>
    public static readonly Vector4 DestructiveButtonActive = FromRgb(0x7E2226);

    /// <summary>Couleur des bordures et séparateurs (#33465A).</summary>
    public static readonly Vector4 Border = FromRgb(0x33465A);

    /// <summary>Couleur des traits discrets entre les éléments d'une liste (#243244).</summary>
    public static readonly Vector4 ItemSeparator = FromRgb(0x243244);

    /// <summary>Couleur des bords de champ et des dés ratés (#415870).</summary>
    public static readonly Vector4 FieldBorder = FromRgb(0x415870);

    /// <summary>Couleur du texte principal (#E8F0F8).</summary>
    public static readonly Vector4 Text = FromRgb(0xE8F0F8);

    /// <summary>Couleur des libellés et onglets inactifs (#A8C2D8).</summary>
    public static readonly Vector4 LabelText = FromRgb(0xA8C2D8);

    /// <summary>Couleur du texte discret et désactivé (#8FAAC3).</summary>
    public static readonly Vector4 MutedText = FromRgb(0x8FAAC3);

    /// <summary>Couleur d'accent des onglets, coches et jauges (#4EC3C4).</summary>
    public static readonly Vector4 Accent = FromRgb(0x4EC3C4);

    /// <summary>Couleur de succès (#5FD6AE).</summary>
    public static readonly Vector4 Success = FromRgb(0x5FD6AE);

    /// <summary>Fond d'un dé réussi (#1B5B4B).</summary>
    public static readonly Vector4 DieSuccessBackground = FromRgb(0x1B5B4B);

    /// <summary>Couleur d'attention (#E8A94A).</summary>
    public static readonly Vector4 Warning = FromRgb(0xE8A94A);

    /// <summary>Couleur d'erreur (#FF9095).</summary>
    public static readonly Vector4 Error = FromRgb(0xFF9095);

    /// <summary>Couleur blanche pour les textes sur fond accentué.</summary>
    public static readonly Vector4 White = FromRgb(0xFFFFFF);

    /// <summary>Traduit le rôle d'un texte en couleur.</summary>
    /// <param name="tone">Rôle du texte.</param>
    /// <returns>La couleur du thème.</returns>
    public static Vector4 For(TextTone tone) => tone switch
    {
        TextTone.Label => LabelText,
        TextTone.Muted => MutedText,
        TextTone.Success => Success,
        TextTone.Warning => Warning,
        TextTone.Error => Error,
        _ => Text,
    };

    private static Vector4 FromRgb(uint rgb) => HexColorConverter.FromRgb(rgb);
}
