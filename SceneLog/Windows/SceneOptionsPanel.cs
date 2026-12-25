using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>Dessine le panneau d'options de lecture et garde son état graphique.</summary>
internal sealed class SceneOptionsPanel
{
    private readonly SceneViewModel _vm;

    /// <summary>Initialise le panneau pour une scène ouverte.</summary>
    public SceneOptionsPanel(SceneViewModel vm)
    {
        _vm = vm;
    }

    /// <summary>Dessine le panneau d'options dans son enfant défilant.</summary>
    public void DrawOptionsPanel(float height)
    {
        var vm = _vm;
        if (vm.Scene is not { } scene)
            return;

        var s = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.ColumnBackground);
        if (ImGui.BeginChild("##options_panel", new Vector2(290f * s, height), false, ImGuiWindowFlags.AlwaysVerticalScrollbar))
        {
            ImGui.BeginDisabled(vm.IsBusy);

            var showHidden = vm.ShowHidden;
            if (ImGui.Checkbox(string.Format(Strings.ShowHiddenCountLabel, vm.HiddenCount), ref showHidden))
                vm.ShowHidden = showHidden;

            ImGui.Separator();

            ImGui.TextColored(UiColors.CellTitleText, Strings.PeopleAndAliasesHeader);
            foreach (var speaker in scene.Speakers)
                DrawPersonOptionRow(vm, scene, speaker);

            ImGui.Separator();

            ImGui.TextColored(UiColors.CellTitleText, Strings.ReadingChannelsHeader);
            if (ImGui.BeginTable("##reader_channels", 2, ImGuiTableFlags.SizingStretchSame, new Vector2(0, 0)))
            {
                foreach (var channel in vm.PresentChannels)
                {
                    ImGui.TableNextColumn();
                    ImGui.PushID($"chan-{channel}");
                    var visible = !scene.ExcludedChannels.Contains(channel);
                    if (ImGui.Checkbox(Strings.ChannelLabel(channel), ref visible))
                        vm.SetChannelVisible(channel, visible);
                    ImGui.PopID();
                }
                ImGui.EndTable();
            }

            ImGui.Separator();

            ImGui.TextColored(UiColors.CellTitleText, Strings.ReadingCleaningHeader);
            var keepRolls = scene.Cleaning.KeepRolls;
            if (ImGui.Checkbox(Strings.KeepRollsLabel, ref keepRolls))
                vm.SetKeepRolls(keepRolls);
            var simpleParentheses = scene.Cleaning.CleanSimpleParentheses;
            if (ImGui.Checkbox(Strings.CleanSimpleParenthesesLabel, ref simpleParentheses))
                vm.SetCleanSimpleParentheses(simpleParentheses);

            ImGui.Separator();

            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
            ImGui.TextWrapped(Strings.ReadingOptionsFooter);
            ImGui.PopStyleColor();

            ImGui.EndDisabled();
        }
        ImGui.EndChild();
        ImGui.PopStyleColor();
    }

    /// <summary>
    /// Une personne du panneau : case, pastille, vrai nom et champ d'alias.
    /// Le brouillon est conservé pendant la frappe et en cas d'échec ; seul le
    /// succès de SaveAlias le retire. Échap restaure l'alias sauvegardé.
    /// </summary>
    private void DrawPersonOptionRow(SceneViewModel vm, Scene scene, Speaker speaker)
    {
        var s = ImGuiHelpers.GlobalScale;
        ImGui.PushID($"person-{speaker.Key}");

        var visible = !scene.ExcludedSpeakers.Contains(speaker.Key);
        var visibleValue = visible;
        if (ImGui.Checkbox("##visible", ref visibleValue))
            vm.SetPersonVisible(speaker.Key, visibleValue);
        ImGui.SameLine();
        UiTheme.DrawDot(SpeakerColors.For(scene, speaker), s);
        ImGui.SameLine();
        var info = PersonNameLabel.Info(scene, speaker);
        ImGui.TextUnformatted(info.Name);
        if (info.HasHomonym && info.World is not null)
        {
            ImGui.SameLine();
            ImGui.TextColored(UiColors.LabelText, info.World);
        }

        var saved = scene.Aliases.TryGetValue(speaker.Key, out var alias) ? alias : "";
        var draft = vm.GetAliasDraft(speaker.Key, saved);
        var edited = draft;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        ImGui.InputTextWithHint("##alias", Strings.AliasLabel, ref edited, 100, ImGuiInputTextFlags.EnterReturnsTrue);
        if (ImGui.IsItemDeactivated() && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            vm.CancelAliasDraft(speaker.Key);
        }
        else if (ImGui.IsItemDeactivatedAfterEdit())
        {
            if (edited != draft)
                vm.SetAliasDraft(speaker.Key, edited);
            vm.SaveAlias(speaker.Key, edited);
        }
        else if (edited != draft)
        {
            vm.SetAliasDraft(speaker.Key, edited);
        }

        ImGui.PopID();
    }
}
