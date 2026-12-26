using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Main;

/// <summary>Onglet Historique : les derniers jets de la session.</summary>
internal sealed class HistoryTab
{
    private readonly Plugin _plugin;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte le moteur.</param>
    internal HistoryTab(Plugin plugin)
    {
        _plugin = plugin;
    }

    private Widgets Widgets => _plugin.Widgets;

    /// <summary>Dessine l'onglet.</summary>
    internal void Draw()
    {
        var history = _plugin.Engine.History;
        if (history.Count == 0)
        {
            Widgets.ColoredText("Aucun jet pour l'instant.", UiColors.MutedText);
            return;
        }

        DrawTable();
        Widgets.WrappedText(
            "Les 8 derniers jets sont gardés jusqu'à la fermeture du jeu.",
            UiColors.MutedText,
            ImGui.GetContentRegionAvail().X);
    }

    private void DrawTable()
    {
        ImGui.PushStyleColor(ImGuiCol.TableBorderLight, UiColors.Border);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, UiTheme.Scale(new Vector2(4f, 8f)));
        try
        {
            if (!ImGui.BeginTable("##history", 4, ImGuiTableFlags.BordersInnerH))
                return;

            try
            {
                ImGui.TableSetupColumn("Action", ImGuiTableColumnFlags.WidthStretch, 1f, 0);
                SetupFixedColumn("Dés", "0 · 0 · 0");
                SetupFixedColumn("Palier", "Palier");
                SetupFixedColumn("Réussites", "Réussites");

                DrawHeader();
                foreach (var entry in _plugin.Engine.History)
                    DrawEntry(entry);
            }
            finally
            {
                ImGui.EndTable();
            }
        }
        finally
        {
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();
        }
    }

    private static void SetupFixedColumn(string label, string widestText)
        => ImGui.TableSetupColumn(
            label,
            ImGuiTableColumnFlags.WidthFixed,
            ImGui.CalcTextSize(widestText).X + UiTheme.Scale(8f),
            0);

    private void DrawHeader()
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        Widgets.ColoredText("Action", UiColors.LabelText);
        ImGui.TableNextColumn();
        Widgets.ColoredText("Dés", UiColors.LabelText);
        ImGui.TableNextColumn();
        Widgets.ColoredText("Palier", UiColors.LabelText);
        ImGui.TableNextColumn();
        DrawRight("Réussites", UiColors.LabelText);
    }

    private void DrawEntry(RollEntry entry)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        Widgets.SingleLineText(
            RollDisplay.ActionName(entry.ActionName),
            UiColors.Text,
            ImGui.GetContentRegionAvail().X);
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(entry.Dice.ToDisplayString());
        ImGui.TableNextColumn();
        Widgets.ColoredText($"{entry.Palier}+", UiColors.LabelText);
        ImGui.TableNextColumn();
        DrawRight(
            entry.TotalSuccesses.ToString(CultureInfo.InvariantCulture),
            UiColors.For(RollDisplay.SuccessTone(entry.TotalSuccesses)));
    }

    private void DrawRight(string text, Vector4 color)
    {
        ImGui.SetCursorPosX(
            ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(text).X);
        Widgets.ColoredText(text, color);
    }
}
