using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SceneLog.Domain.Export;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>Dessine l'aperçu HTML avec hauteurs mises en cache et uniquement les éléments visibles.</summary>
/// <remarks>TextUnformatted préserve les pourcentages et balises ; les noms utilisent la palette sombre de l'export.</remarks>
internal sealed class ExportHtmlPreviewView
{
    private const float TitleScale = 1.3f;

    private ExportPreview? _preview;
    private float _width = -1f;
    private float _font = -1f;
    private readonly List<float> _heights = new();
    private float _totalHeight;

    /// <summary>Dessine l'aperçu dans le child courant, avec largeur mesurée dans ce child.</summary>
    public void Draw(ExportPreview preview, float width, float viewHeight)
    {
        var font = ImGui.GetFontSize();
        if (!ReferenceEquals(_preview, preview) || width != _width || font != _font)
        {
            _preview = preview;
            _width = width;
            _font = font;
            ComputeHeights(preview, width);
        }

        ImGui.Dummy(new Vector2(0, _totalHeight));

        var scrollY = ImGui.GetScrollY();
        var top = scrollY - 10f;
        var bottom = scrollY + viewHeight + 10f;
        var y = 0f;
        for (var i = 0; i < preview.Elements.Count; i++)
        {
            var h = _heights[i];
            if (y + h >= top && y <= bottom)
            {
                ImGui.SetCursorPos(new Vector2(0, y));
                DrawElement(preview.Elements[i], width);
            }
            y += h;
        }
    }

    private void ComputeHeights(ExportPreview preview, float width)
    {
        var gap = 10f * ImGuiHelpers.GlobalScale;
        _heights.Clear();
        _totalHeight = 0f;
        foreach (var element in preview.Elements)
        {
            var h = ElementHeight(element, width) + gap;
            _heights.Add(h);
            _totalHeight += h;
        }
    }

    /// <summary>Hauteur d'un élément, qui doit rester identique à son dessin.</summary>
    private static float ElementHeight(ExportPreviewElement element, float width)
    {
        var s = ImGuiHelpers.GlobalScale;
        switch (element.Kind)
        {
            case ExportPreviewElementKind.Title:
                ImGui.SetWindowFontScale(TitleScale);
                var titleHeight = ImGui.CalcTextSize(element.Text, false, width).Y;
                ImGui.SetWindowFontScale(1f);
                return titleHeight;

            case ExportPreviewElementKind.Place:
                return ImGui.GetTextLineHeight();

            case ExportPreviewElementKind.Quote:
                // Le retrait de 14 px réduit d'autant la largeur mesurée pour le retour à la ligne.
                return ImGui.CalcTextSize(element.Text, false, width - 14f * s).Y;

            default:
                return ImGui.CalcTextSize(element.Text, false, width).Y;
        }
    }

    private static void DrawElement(ExportPreviewElement element, float width)
    {
        switch (element.Kind)
        {
            case ExportPreviewElementKind.Title:
                ImGui.SetWindowFontScale(TitleScale);
                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
                ImGui.TextUnformatted(element.Text);
                ImGui.PopTextWrapPos();
                ImGui.SetWindowFontScale(1f);
                break;

            case ExportPreviewElementKind.Meta:
            case ExportPreviewElementKind.Participants:
                ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
                ImGui.TextUnformatted(element.Text);
                ImGui.PopTextWrapPos();
                ImGui.PopStyleColor();
                break;

            case ExportPreviewElementKind.Place:
                var size = ImGui.CalcTextSize(element.Text);
                var pos = ImGui.GetCursorScreenPos();
                ImGui.GetWindowDrawList().AddText(
                    new Vector2(pos.X + (width - size.X) / 2f, pos.Y),
                    ImGui.GetColorU32(UiColors.LabelText),
                    element.Text);
                break;

            case ExportPreviewElementKind.Quote:
                DrawQuote(element, width);
                break;

            default:
                DrawLine(element, width);
                break;
        }
    }

    private static void DrawLine(ExportPreviewElement element, float wrapWidth)
    {
        // Redessiner le préfixe et le nom colorés par-dessus le texte avec retour à la ligne.
        UiTheme.DrawWrappedTextWithHead(
            element.Text, wrapWidth,
            string.IsNullOrEmpty(element.Prefix) ? null : element.Prefix, UiColors.LabelText,
            element.Name, NameColor(element.ColorIndex));
    }

    private static void DrawQuote(ExportPreviewElement element, float width)
    {
        var s = ImGuiHelpers.GlobalScale;
        var textWidth = width - 14f * s;
        var min = ImGui.GetCursorScreenPos();
        var textHeight = ImGui.CalcTextSize(element.Text, false, textWidth).Y;

        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(min, min + new Vector2(width, textHeight),
            ImGui.GetColorU32(UiColors.ColumnBackground));
        drawList.AddRectFilled(min, min + new Vector2(3f * s, textHeight),
            ImGui.GetColorU32(UiColors.LabelText));

        ImGui.SetCursorPos(new Vector2(14f * s, ImGui.GetCursorPosY()));
        DrawLine(element, textWidth);
    }

    /// <summary>Couleur d'un nom dans la palette sombre de l'export.</summary>
    private static Vector4 NameColor(int colorIndex)
        => colorIndex >= 0 && colorIndex < ExportNamePalette.DarkRgb.Count
            ? UiColors.FromHex(ExportNamePalette.DarkRgb[colorIndex])
            : UiColors.CellTitleText;
}
