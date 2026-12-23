using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Thème commun de l'interface SceneLog (lot 8) : styles et couleurs poussés autour
/// du contenu de chaque fenêtre. Utilisée par MainWindow maintenant, par SceneWindow
/// et ExportWindow dans les lots 8.3 et 8.4. Les tailles sont multipliées par
/// ImGuiHelpers.GlobalScale ; les couleurs viennent de <see cref="UiColors"/>.
/// </summary>
public static class UiTheme
{
    private const int Vars = 5;
    private const int Colors = 10;

    /// <summary>Pousse les 5 variables de style et les 10 couleurs du thème.</summary>
    public static void Push()
    {
        var s = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(10, 6) * s);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 8) * s);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(8, 5) * s);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 4f * s);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 4f * s);

        Color(ImGuiCol.Text, 0xF2F2F4);
        Color(ImGuiCol.Button, 0x3D3D42);
        Color(ImGuiCol.ButtonHovered, 0x505057);
        Color(ImGuiCol.ButtonActive, 0x5B5B64);
        Color(ImGuiCol.FrameBg, 0x2A2A2E);
        Color(ImGuiCol.FrameBgHovered, 0x34343A);
        Color(ImGuiCol.FrameBgActive, 0x3D3D42);
        Color(ImGuiCol.Separator, 0x3A3A40);
        Color(ImGuiCol.TableHeaderBg, 0x1B1B1E);
        Color(ImGuiCol.PopupBg, 0x26262B);
    }

    /// <summary>Retire les couleurs et variables poussées par <see cref="Push"/>.</summary>
    public static void Pop()
    {
        ImGui.PopStyleColor(Colors);
        ImGui.PopStyleVar(Vars);
    }

    /// <summary>Place la suite sur la MÊME ligne, collée à droite.</summary>
    /// <param name="width">Largeur réservée à droite (boutons à venir).</param>
    public static void AlignRight(float width)
    {
        ImGui.SameLine();
        var free = ImGui.GetContentRegionAvail().X - width;
        if (free > 0)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + free);
    }

    /// <summary>
    /// Bouton radio dessiné à la main (cercle + texte, pas de widget natif ImGui) :
    /// cercle vide, disque plein coloré si actif. Retourne vrai au clic.
    /// </summary>
    /// <param name="id">Identifiant ImGui unique.</param>
    /// <param name="label">Texte à droite du cercle.</param>
    /// <param name="active">État coché.</param>
    public static bool Radio(string id, string label, bool active)
    {
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var radius = 6f * s;
        var textSize = ImGui.CalcTextSize(label);
        var height = ImGui.GetFrameHeight();
        var width = radius * 2f + style.ItemSpacing.X + textSize.X;

        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, new Vector2(width, height));
        var hovered = ImGui.IsItemHovered();

        var drawList = ImGui.GetWindowDrawList();
        var center = new Vector2(pos.X + radius, pos.Y + height / 2f);
        var circleColor = ImGui.GetColorU32(hovered ? UiColors.MainButtonHovered : UiColors.LabelText);
        drawList.AddCircle(center, radius, circleColor, 0, 1.5f * s);
        if (active)
            drawList.AddCircleFilled(center, radius * 0.55f, ImGui.GetColorU32(UiColors.TabUnderline));

        var textColor = ImGui.GetColorU32(active ? UiColors.TabActiveText : UiColors.LabelText);
        drawList.AddText(
            new Vector2(pos.X + radius * 2f + style.ItemSpacing.X, pos.Y + (height - textSize.Y) / 2f),
            textColor,
            label);

        return clicked;
    }

    private static void Color(ImGuiCol target, uint rgb)
        => ImGui.PushStyleColor(target, UiColors.FromHex(rgb));
}
