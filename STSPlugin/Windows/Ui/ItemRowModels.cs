using System;
using System.Collections.Generic;
using System.Numerics;

namespace STSPlugin.Windows.Ui;

/// <summary>Décrit une étiquette colorée affichée à côté du nom d'une ligne d'élément.</summary>
/// <param name="Text">Texte de l'étiquette.</param>
/// <param name="Color">Couleur du texte.</param>
/// <param name="HasStar">Indique si l'étoile des certifications précède le texte.</param>
public sealed record ItemRowTag(string Text, Vector4 Color, bool HasStar = false)
{
    /// <summary>Étiquette d'un trait certifié.</summary>
    public static ItemRowTag Certified { get; } = new("Certifié", UiColors.Text, HasStar: true);
}

/// <summary>Contenu d'une ligne d'élément.</summary>
/// <param name="Name">Nom, coupé avec une infobulle s'il est trop long.</param>
/// <param name="Description">Description, avec retour à la ligne.</param>
public sealed record ItemRowContent(string Name, string Description)
{
    /// <summary>Niveau et niveau maximal de la jauge, ou null sans jauge.</summary>
    public (int Level, int MaxLevel)? Gauge { get; init; }

    /// <summary>Ligne colorée entre le nom et la description (ex : l'effet d'un objet), ou null.</summary>
    public (string Text, Vector4 Color)? Highlight { get; init; }

    /// <summary>Étiquettes affichées après le nom, à la ligne si elles ne tiennent pas.</summary>
    public IReadOnlyList<ItemRowTag> Tags { get; init; } = [];

    /// <summary>Actions alignées à droite.</summary>
    public IReadOnlyList<ItemRowAction> Actions { get; init; } = [];

    /// <summary>Raison qui empêche l'action. Elle remplace la description, déplacée en infobulle.</summary>
    public string? Refusal { get; init; }
}

/// <summary>Décrit une action alignée à droite d'une ligne d'élément.</summary>
/// <param name="Id">Identifiant stable de l'action.</param>
/// <param name="Label">Libellé du bouton.</param>
/// <param name="Kind">Style du bouton.</param>
/// <param name="Callback">Opération exécutée après un clic accepté.</param>
/// <param name="Enabled">Indique si l'action accepte les clics.</param>
/// <param name="DisabledReason">Raison affichée en infobulle lorsque l'action est désactivée.</param>
public sealed record ItemRowAction(
    string Id,
    string Label,
    ButtonKind Kind,
    Action Callback,
    bool Enabled = true,
    string? DisabledReason = null);
