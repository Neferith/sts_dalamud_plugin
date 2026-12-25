using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using System;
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

    /// <summary>Pousse les trois couleurs du bouton principal rouge.</summary>
    public static void PushMainButton()
    {
        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
    }

    /// <summary>Retire les trois couleurs poussées par <see cref="PushMainButton"/>.</summary>
    public static void PopMainButton() => ImGui.PopStyleColor(3);

    /// <summary>
    /// Commence une boîte avec une marge intérieure de 12 x 8 à l'échelle.
    /// Appeler <see cref="EndBox"/> dans tous les cas, même si le child est replié.
    /// </summary>
    /// <param name="id">Identifiant ImGui du child.</param>
    /// <param name="height">Hauteur de la boîte.</param>
    /// <param name="border">Bordure du child, selon la boîte.</param>
    /// <returns>Le résultat de <see cref="ImGui.BeginChild(string, Vector2, bool, ImGuiWindowFlags)"/>.</returns>
    public static bool BeginBox(string id, float height, bool border)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * ImGuiHelpers.GlobalScale);
        return ImGui.BeginChild(
            id,
            new Vector2(0, height),
            border,
            ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar);
    }

    /// <summary>Termine une boîte commencée par <see cref="BeginBox"/>.</summary>
    public static void EndBox()
    {
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    /// <summary>
    /// Place la suite sur la MÊME ligne, collée à droite.
    /// NÉCESSITE un élément déjà dessiné sur la ligne : SameLine() remonte dessus
    /// (sans élément avant, il remonterait sur la ligne précédente). Pour commencer
    /// une ligne à droite, utiliser <see cref="AlignRightNewLine"/>.
    /// </summary>
    /// <param name="width">Largeur réservée à droite (boutons à venir).</param>
    public static void AlignRight(float width)
    {
        ImGui.SameLine();
        var free = ImGui.GetContentRegionAvail().X - width;
        if (free > 0)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + free);
    }

    /// <summary>
    /// Place la suite sur une NOUVELLE ligne, collée à droite (SANS SameLine) :
    /// à utiliser quand aucun élément n'a encore été dessiné sur la ligne.
    /// </summary>
    /// <param name="width">Largeur réservée à droite (boutons à venir).</param>
    public static void AlignRightNewLine(float width)
    {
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

    /// <summary>Espace vertical entre les blocs (14 px, à l'échelle).</summary>
    public static void VSpace(float scale)
        => ImGui.Dummy(new Vector2(0, 14f * scale));

    /// <summary>
    /// Séparateur horizontal aux mêmes marges que le contenu, puis avance le curseur.
    /// </summary>
    public static void HSeparator()
    {
        var style = ImGui.GetStyle();
        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var y = pos.Y + style.ItemSpacing.Y * 0.5f;
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(pos.X, y),
            new Vector2(pos.X + width, y),
            ImGui.GetColorU32(ImGuiCol.Separator),
            1f);
        ImGui.Dummy(new Vector2(width, style.ItemSpacing.Y));
    }

    /// <summary>Bouton éventuellement désactivé, avec taille automatique.</summary>
    public static void DisabledButton(string label, bool disabled, Action onClick)
        => DisabledButton(label, disabled, onClick, Vector2.Zero);

    /// <summary>Bouton éventuellement désactivé ; Vector2.Zero = taille automatique.</summary>
    public static void DisabledButton(string label, bool disabled, Action onClick, Vector2 size)
    {
        if (disabled)
            ImGui.BeginDisabled();
        var clicked = ImGui.Button(label, size);
        if (disabled)
            ImGui.EndDisabled();
        if (clicked && !disabled)
            onClick();
    }

    private static void Color(ImGuiCol target, uint rgb)
        => ImGui.PushStyleColor(target, UiColors.FromHex(rgb));

    /// <summary>
    /// Largeur exacte de boutons côte à côte : CalcTextSize de chaque libellé +
    /// FramePadding du style (×2) + ItemSpacing entre les boutons. Aucune valeur estimée.
    /// </summary>
    public static float MeasureButtonsWidth(params string[] labels)
    {
        var style = ImGui.GetStyle();
        var width = 0f;
        for (var i = 0; i < labels.Length; i++)
        {
            if (i > 0)
                width += style.ItemSpacing.X;
            width += ImGui.CalcTextSize(labels[i]).X + 2f * style.FramePadding.X;
        }
        return width;
    }

    /// <summary>
    /// Point coloré dessiné au draw list (AddCircleFilled), centré verticalement sur
    /// la hauteur d'un bouton. Avance le curseur de la largeur du point.
    /// </summary>
    public static void DrawDot(Vector4 color, float scale)
    {
        var radius = 4f * scale;
        var pos = ImGui.GetCursorScreenPos();
        var frameHeight = ImGui.GetFrameHeight();
        var center = new Vector2(pos.X + radius, pos.Y + frameHeight / 2f);
        ImGui.GetWindowDrawList().AddCircleFilled(center, radius, ImGui.GetColorU32(color));
        ImGui.Dummy(new Vector2(radius * 2f, frameHeight));
    }

    /// <summary>
    /// Dessine un texte entier avec retour à la ligne (TextUnformatted), puis
    /// redessine par-dessus (AddText, mêmes positions) une tête colorée : préfixe
    /// puis nom. Technique extraite de SceneWindow (lot 8.5) et partagée avec
    /// l'aperçu HTML de la fenêtre d'export — l'affichage de la lecture ne change
    /// pas. La tête doit être EN TÊTE de <paramref name="text"/> (préfixe puis nom).
    /// Elle n'est PAS redessinée si préfixe + nom sont plus larges que la ligne.
    /// </summary>
    /// <param name="text">Texte complet, tête comprise.</param>
    /// <param name="wrapWidth">Largeur de retour à la ligne.</param>
    /// <param name="prefix">Préfixe à redessiner en tête (heure, canal), null s'il n'y en a pas.</param>
    /// <param name="prefixColor">Couleur du préfixe.</param>
    /// <param name="name">Nom à redessiner juste après le préfixe, null s'il n'y en a pas.</param>
    /// <param name="nameColor">Couleur du nom.</param>
    public static void DrawWrappedTextWithHead(string text, float wrapWidth,
        string? prefix, Vector4 prefixColor, string? name, Vector4 nameColor)
    {
        var pos = ImGui.GetCursorScreenPos();

        // Texte entier avec retour à la ligne. TextUnformatted : jamais interprété
        // comme un format ImGui (« % »).
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + wrapWidth);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();

        var prefixWidth = prefix is null ? 0f : ImGui.CalcTextSize(prefix).X;
        var nameWidth = name is null ? 0f : ImGui.CalcTextSize(name).X;
        if (prefixWidth + nameWidth > wrapWidth)
            return; // tête plus large que la ligne : pas de redessin

        var drawList = ImGui.GetWindowDrawList();
        if (prefix is not null)
            drawList.AddText(pos, ImGui.GetColorU32(prefixColor), prefix);
        if (name is not null)
            drawList.AddText(pos + new Vector2(prefixWidth, 0f), ImGui.GetColorU32(nameColor), name);
    }
}
