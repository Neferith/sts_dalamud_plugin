using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Formulaire d'enregistrement, scènes interrompues, bouton Démarrer et dernière
/// scène. Les participants sont dessinés par la vue qui lui est fournie.
/// </summary>
internal sealed class RecordingView
{
    private readonly RecordingViewModel _vm;
    private readonly ParticipantsView _participantsView;

    /// <summary>Initialise la vue avec le view model et la vue des participants.</summary>
    public RecordingView(RecordingViewModel vm, ParticipantsView participantsView)
    {
        _vm = vm;
        _participantsView = participantsView;
    }

    /// <summary>Dessine l'onglet Enregistrement avec le même ordre qu'auparavant.</summary>
    public void DrawRecordingTab()
    {
        if (_vm.IsRecording)
        {
            _participantsView.DrawParticipantsSection(reservedBottom: 0f);
            return;
        }

        var scale = ImGuiHelpers.GlobalScale;
        DrawInterruptedAmber();
        if (_vm.Interrupted.Count > 0)
            UiTheme.VSpace(scale);
        DrawStartForm();

        var last = _vm.LastScene;
        if (last is not null)
        {
            var blockHeight = LastSceneBlockHeight();
            var availY = ImGui.GetContentRegionAvail().Y;
            if (availY > blockHeight + 14f * scale)
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + availY - blockHeight);
            DrawLastScene(last);
        }
    }

    private void DrawInterruptedAmber()
    {
        if (_vm.Interrupted.Count == 0)
            return;

        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var boxHeight = ImGui.GetFrameHeight() + 16f * s;

        foreach (var scene in _vm.Interrupted)
        {
            ImGui.PushID($"int-{scene.Id}");
            ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.InterruptedBackground);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * s);
            if (ImGui.BeginChild("##int_row", new Vector2(0, boxHeight), false,
                    ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar))
            {
                var buttonsWidth = UiTheme.MeasureButtonsWidth(Strings.ResumeButton, Strings.FinishButton);
                var text = string.Format(
                    Strings.InterruptedRowLabel,
                    scene.Title,
                    MainWindowModel.CountLabel(scene.EntryCount, Strings.LineSingular, Strings.LinePlural));
                ImGui.PushStyleColor(ImGuiCol.Text, UiColors.InterruptedText);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(MainWindowModel.FitText(
                    text,
                    ImGui.GetContentRegionAvail().X - buttonsWidth - 2f * style.ItemSpacing.X,
                    t => ImGui.CalcTextSize(t).X));
                ImGui.PopStyleColor();

                UiTheme.AlignRight(buttonsWidth);
                UiTheme.DisabledButton(
                    Strings.ResumeButton,
                    _vm.IsBusy || !_vm.CanResumeInterrupted,
                    () => _vm.ResumeInterrupted(scene.Id));
                ImGui.SameLine();
                UiTheme.DisabledButton(
                    Strings.FinishButton,
                    _vm.IsBusy,
                    () => _vm.FinishInterrupted(scene.Id));
            }
            ImGui.EndChild();
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();
            ImGui.PopID();
        }
    }

    private void DrawStartForm()
    {
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        var avail = ImGui.GetContentRegionAvail().X - style.ItemSpacing.X;
        var titleWidth = avail * 0.6f;
        var placeWidth = avail * 0.4f;
        var rowStartX = ImGui.GetCursorPosX();
        ImGui.TextColored(UiColors.LabelText, Strings.TitleLabel);
        ImGui.SameLine(rowStartX + titleWidth + style.ItemSpacing.X);
        ImGui.TextColored(UiColors.LabelText, Strings.PlaceLabel);
        ImGui.SetNextItemWidth(titleWidth);
        var title = _vm.Title;
        if (ImGui.InputText("##start_title", ref title, 100))
            _vm.Title = title;
        ImGui.SameLine();
        ImGui.SetNextItemWidth(placeWidth);
        var place = _vm.Place;
        if (ImGui.InputText("##start_place", ref place, 100))
            _vm.Place = place;

        UiTheme.VSpace(s);

        var buffered = _vm.BufferedCount;
        var hasLastScene = _vm.LastScene is not null;
        _participantsView.DrawParticipantsSection(ReservedBottomHeight(buffered > 0, hasLastScene));

        if (buffered > 0)
        {
            UiTheme.VSpace(s);
            var label = string.Format(
                Strings.IncludeRecentLabel,
                _vm.BufferMinutes,
                MainWindowModel.CountLabel(buffered, Strings.MessageSingular, Strings.MessagePlural)) + "###include_recent";
            var includeRecent = _vm.IncludeRecent;
            if (ImGui.Checkbox(label, ref includeRecent))
                _vm.IncludeRecent = includeRecent;
            UiTheme.VSpace(s);
        }
        else
        {
            _vm.IncludeRecent = false;
            UiTheme.VSpace(s);
        }

        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
        UiTheme.DisabledButton(
            Strings.StartRecordingButton,
            _vm.IsBusy,
            _vm.Start,
            new Vector2(ImGui.GetContentRegionAvail().X, 44f * s));
        ImGui.PopStyleColor(3);
    }

    private float ReservedBottomHeight(bool bufferVisible, bool hasLastScene)
    {
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var vSpace = 14f * s + style.ItemSpacing.Y;

        var height = vSpace;
        if (bufferVisible)
            height += ImGui.GetFrameHeightWithSpacing() + vSpace;
        height += 44f * s + style.ItemSpacing.Y;
        if (hasLastScene)
            height += LastSceneBlockHeight();
        return height;
    }

    private static float LastSceneBlockHeight()
    {
        var style = ImGui.GetStyle();
        return 2f * style.ItemSpacing.Y
            + ImGui.GetTextLineHeightWithSpacing()
            + ImGui.GetFrameHeightWithSpacing();
    }

    private void DrawLastScene(Scene last)
    {
        var style = ImGui.GetStyle();
        UiTheme.HSeparator();
        ImGui.TextColored(UiColors.LabelText, Strings.LastSceneHeader);

        var buttonsWidth = UiTheme.MeasureButtonsWidth(Strings.ReadButton, Strings.ExportButton);
        var text = $"{last.Title} — {MainWindowModel.CountLabel(last.EntryCount, Strings.LineSingular, Strings.LinePlural)}";
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(MainWindowModel.FitText(
            text,
            ImGui.GetContentRegionAvail().X - buttonsWidth - 2f * style.ItemSpacing.X,
            t => ImGui.CalcTextSize(t).X));

        UiTheme.AlignRight(buttonsWidth);
        if (ImGui.Button(Strings.ReadButton))
            _vm.OpenReader(last.Id, last.Title);
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportButton))
            _vm.OpenExport(last.Id, last.Title);
    }
}
