using System;
using System.Numerics;

namespace STSPlugin.Windows.Ui;

/// <summary>Décrit une étiquette colorée affichée à côté du nom d'une ligne d'élément.</summary>
/// <param name="Text">Texte de l'étiquette.</param>
/// <param name="Color">Couleur du texte.</param>
public sealed record ItemRowTag(string Text, Vector4 Color);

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
