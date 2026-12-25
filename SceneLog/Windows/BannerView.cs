using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>Bandeau de la scène active, dessiné sur les trois onglets.</summary>
internal sealed class BannerView
{
    private readonly MainViewModel _vm;

    /// <summary>Initialise la vue avec son view model.</summary>
    public BannerView(MainViewModel vm) => _vm = vm;

    /// <summary>Dessine le bandeau et retourne vrai, ou ne dessine rien et retourne faux.</summary>
    public bool Draw()
    {
        if (!_vm.HasBanner)
            return false;

        var isPaused = _vm.IsPaused;
        var busy = _vm.IsBusy;
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var pauseLabel = isPaused ? Strings.ResumeButton : Strings.PauseButton;
        var buttonsWidth = UiTheme.MeasureButtonsWidth(
            Strings.ReadButton, Strings.ExportButton, pauseLabel, Strings.StopButton);

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.BannerBackground);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * s);
        if (ImGui.BeginChild("##banner", new Vector2(0, ImGui.GetFrameHeight() + 16f * s), false,
                ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar))
        {
            var dotWidth = 8f * s + style.ItemSpacing.X;
            var text = MainWindowModel.FitText(
                _vm.BannerText,
                ImGui.GetContentRegionAvail().X - buttonsWidth - dotWidth - 2f * style.ItemSpacing.X,
                t => ImGui.CalcTextSize(t).X);

            var dotColor = isPaused ? UiColors.PausedDot : UiColors.RecordingDot;
            UiTheme.DrawDot(dotColor, s);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(text);

            UiTheme.AlignRight(buttonsWidth);
            if (ImGui.Button(Strings.ReadButton))
                _vm.OpenReader();
            ImGui.SameLine();
            if (ImGui.Button(Strings.ExportButton))
                _vm.OpenExport();
            ImGui.SameLine();
            if (isPaused)
                UiTheme.DisabledButton(Strings.ResumeButton, busy, _vm.Resume);
            else
                UiTheme.DisabledButton(Strings.PauseButton, busy, _vm.Pause);
            ImGui.SameLine();
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
            UiTheme.DisabledButton(Strings.StopButton, busy, _vm.Stop);
            ImGui.PopStyleColor(3);
        }
        ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
        return true;
    }
}
