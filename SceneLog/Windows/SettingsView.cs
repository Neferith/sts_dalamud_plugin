using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>Onglet Réglages. Le brouillon du curseur reste dans la vue.</summary>
internal sealed class SettingsView
{
    private readonly SettingsViewModel _vm;
    private int _bufferDraft;

    /// <summary>Initialise la vue avec son view model.</summary>
    public SettingsView(SettingsViewModel vm) => _vm = vm;

    /// <summary>Dessine toute la zone défilante des réglages.</summary>
    public void Draw()
    {
        var s = ImGuiHelpers.GlobalScale;
        if (ImGui.BeginChild("##settings_scroll", Vector2.Zero, false))
        {
            var contentWidth = Math.Min(ImGui.GetContentRegionAvail().X, 760f * s);

            ImGui.TextColored(UiColors.CellTitleText, Strings.SettingsChannelsHeader);
            DrawChannelGroups(contentWidth);

            SpacedHSeparator(s);

            ImGui.TextColored(UiColors.CellTitleText, Strings.BufferSectionTitle);
            ImGui.SetNextItemWidth(contentWidth);
            ImGui.SliderInt("##buffer_slider", ref _bufferDraft, 0, 60, "%d min");
            if (ImGui.IsItemDeactivatedAfterEdit())
                _vm.SetBufferMinutes(_bufferDraft);
            else if (!ImGui.IsItemActive())
                _bufferDraft = _vm.BufferMinutes;

            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + contentWidth);
            ImGui.TextWrapped(Strings.BufferHintLabel);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();

            SpacedHSeparator(s);

            ImGui.TextColored(UiColors.CellTitleText, Strings.CleaningHeader);
            var keepRolls = _vm.KeepRolls;
            if (ImGui.Checkbox(Strings.KeepRollsLabel, ref keepRolls))
                _vm.KeepRolls = keepRolls;
            var simpleParentheses = _vm.CleanSimpleParentheses;
            if (ImGui.Checkbox(Strings.CleanSimpleParenthesesLabel, ref simpleParentheses))
                _vm.CleanSimpleParentheses = simpleParentheses;
        }
        ImGui.EndChild();
    }

    private void DrawChannelGroups(float tableWidth)
    {
        var groups = SettingsModel.ChannelGroups;
        for (var i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            ImGui.PushID($"chan_group_{i}");
            ImGui.TextColored(UiColors.LabelText, group.Title);
            if (ImGui.BeginTable($"##channels_{i}", 3, ImGuiTableFlags.SizingStretchSame, new Vector2(tableWidth, 0)))
            {
                foreach (var box in group.Channels)
                {
                    ImGui.TableNextColumn();
                    var enabled = _vm.IsChannelEnabled(box.Channel);
                    if (ImGui.Checkbox(box.Label, ref enabled))
                        _vm.SetChannelEnabled(box.Channel, enabled);
                }
                ImGui.EndTable();
            }
            ImGui.PopID();
        }
    }

    private static void SpacedHSeparator(float s)
    {
        ImGui.Dummy(new Vector2(0, 12f * s));
        UiTheme.HSeparator();
        ImGui.Dummy(new Vector2(0, 12f * s));
    }
}
