using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using STSPlugin.Presentation;
using System.Numerics;

namespace STSPlugin.Windows.Ui;

/// <summary>Applique les couleurs et mesures communes sans laisser de style empilé après une erreur.</summary>
internal static class UiTheme
{
    private const int WindowColorCount = 5;
    private const int WindowVarCount = 1;
    private const int ContentColorCount = 14;
    private const int ContentVarCount = 5;

    internal static void PushWindow()
    {
        var colors = 0;
        var vars = 0;
        try
        {
            ImGui.PushStyleColor(ImGuiCol.WindowBg, UiColors.WindowBackground); colors++;
            ImGui.PushStyleColor(ImGuiCol.PopupBg, UiColors.WindowBackground); colors++;
            ImGui.PushStyleColor(ImGuiCol.TitleBg, UiColors.TitleBackground); colors++;
            ImGui.PushStyleColor(ImGuiCol.TitleBgActive, UiColors.TitleBackground); colors++;
            ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, UiColors.TitleBackground); colors++;
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Scale(new Vector2(16f, 12f))); vars++;
        }
        catch
        {
            try
            {
                if (vars > 0)
                    ImGui.PopStyleVar(vars);
            }
            finally
            {
                if (colors > 0)
                    ImGui.PopStyleColor(colors);
            }

            throw;
        }
    }

    internal static void PopWindow()
    {
        try
        {
            ImGui.PopStyleVar(WindowVarCount);
        }
        finally
        {
            ImGui.PopStyleColor(WindowColorCount);
        }
    }

    internal static void PushContent()
    {
        var colors = 0;
        var vars = 0;
        try
        {
            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.Text); colors++;
            ImGui.PushStyleColor(ImGuiCol.TextDisabled, UiColors.MutedText); colors++;
            ImGui.PushStyleColor(ImGuiCol.FrameBg, UiColors.FieldBackground); colors++;
            ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, UiColors.CardBackground); colors++;
            ImGui.PushStyleColor(ImGuiCol.FrameBgActive, UiColors.Button); colors++;
            ImGui.PushStyleColor(ImGuiCol.Header, UiColors.Button); colors++;
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, UiColors.ButtonHovered); colors++;
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, UiColors.ButtonActive); colors++;
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.Button); colors++;
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.ButtonHovered); colors++;
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.ButtonActive); colors++;
            ImGui.PushStyleColor(ImGuiCol.Border, UiColors.Border); colors++;
            ImGui.PushStyleColor(ImGuiCol.Separator, UiColors.Border); colors++;
            ImGui.PushStyleColor(ImGuiCol.CheckMark, UiColors.Accent); colors++;

            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Scale(new Vector2(8f, 8f))); vars++;
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Scale(new Vector2(10f, 6f))); vars++;
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, Scale(4f)); vars++;
            ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, Scale(4f)); vars++;
            ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f); vars++;
        }
        catch
        {
            try
            {
                if (vars > 0)
                    ImGui.PopStyleVar(vars);
            }
            finally
            {
                if (colors > 0)
                    ImGui.PopStyleColor(colors);
            }

            throw;
        }
    }

    internal static void PopContent()
    {
        try
        {
            ImGui.PopStyleVar(ContentVarCount);
        }
        finally
        {
            ImGui.PopStyleColor(ContentColorCount);
        }
    }

    /// <summary>Met une mesure à l'échelle de Dalamud.</summary>
    internal static float Scale(float value) => WidgetMetrics.Scale(value, ImGuiHelpers.GlobalScale);

    /// <summary>Met des dimensions à l'échelle de Dalamud.</summary>
    internal static Vector2 Scale(Vector2 value) => WidgetMetrics.Scale(value, ImGuiHelpers.GlobalScale);
}
