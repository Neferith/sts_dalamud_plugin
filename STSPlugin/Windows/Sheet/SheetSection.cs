using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Éléments communs aux onglets de la fiche.</summary>
internal static class SheetSection
{
    private const float TitleGap = 6f;
    private const float SeparatorGap = 8f;

    /// <summary>Dessine un titre de section.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="title">Titre.</param>
    internal static void DrawTitle(Widgets widgets, string title)
    {
        widgets.ColoredText(title, UiColors.LabelText);
        EndTitle();
    }

    /// <summary>Dessine un titre de section, avec une valeur à droite.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="title">Titre.</param>
    /// <param name="value">Valeur affichée à droite.</param>
    /// <param name="valueColor">Couleur de la valeur.</param>
    internal static void DrawTitle(Widgets widgets, string title, string value, Vector4 valueColor)
    {
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        widgets.ColoredText(title, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - ImGui.CalcTextSize(value).X);
        widgets.ColoredText(value, valueColor);
        EndTitle();
    }

    /// <summary>Dessine un titre de section, avec un bouton à droite.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="title">Titre.</param>
    /// <param name="buttonLabel">Libellé du bouton.</param>
    /// <param name="isBusy">Indique qu'une opération est en cours : le bouton est alors grisé.</param>
    /// <returns>Vrai si le bouton vient d'être cliqué.</returns>
    internal static bool DrawTitle(Widgets widgets, string title, string buttonLabel, bool isBusy)
    {
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        widgets.RowText(title, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - Widgets.ButtonWidth(buttonLabel));
        ImGui.PushID(title);
        var clicked = widgets.Button(buttonLabel, enabled: !isBusy, disabledReason: "Opération en cours.");
        ImGui.PopID();
        EndTitle();
        return clicked;
    }

    /// <summary>Dessine un libellé et sa valeur sur une ligne.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="label">Libellé.</param>
    /// <param name="value">Valeur, ou null si elle est absente.</param>
    /// <param name="emptyText">Texte affiché sans valeur.</param>
    /// <param name="labelWidth">Largeur du libellé, avant mise à l'échelle.</param>
    internal static void DrawValue(Widgets widgets, string label, string? value, string emptyText, float labelWidth)
    {
        var x = ImGui.GetCursorPosX();
        widgets.ColoredText(label, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(x + UiTheme.Scale(labelWidth));
        widgets.SingleLineText(
            value ?? emptyText,
            value is null ? UiColors.MutedText : UiColors.Text,
            ImGui.GetContentRegionAvail().X);
    }

    /// <summary>Détache un titre de la liste qui le suit, plus que deux éléments entre eux.</summary>
    internal static void EndTitle() => AddGap(TitleGap);

    /// <summary>Dessine le trait qui sépare deux sections, avec plus d'air qu'entre deux éléments.</summary>
    internal static void DrawSeparator()
    {
        AddGap(SeparatorGap);
        ImGui.Separator();
        AddGap(SeparatorGap);
    }

    /// <summary>Crée le bouton « Retirer » d'une ligne.</summary>
    /// <param name="remove">Opération lancée au clic.</param>
    /// <param name="isBusy">Indique qu'une opération est en cours.</param>
    /// <returns>L'action de la ligne.</returns>
    internal static ItemRowAction RemoveAction(Action remove, bool isBusy)
        => new("remove", "Retirer", ButtonKind.GhostDestructive, remove, !isBusy, "Opération en cours.");

    private static void AddGap(float gap) => ImGui.SetCursorPosY(ImGui.GetCursorPosY() + UiTheme.Scale(gap));
}
