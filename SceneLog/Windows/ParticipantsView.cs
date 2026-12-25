using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Boutons radio, colonnes et lignes de personnes pour le choix des participants.
/// Le contexte avant/après démarrage et toutes les données viennent du view model.
/// </summary>
internal sealed class ParticipantsView
{
    private readonly ParticipantsViewModel _vm;

    /// <summary>Initialise la vue avec son view model.</summary>
    public ParticipantsView(ParticipantsViewModel vm) => _vm = vm;

    /// <summary>
    /// Dessine « Qui enregistrer ? ». Pendant une scène les radios sont sur une ligne,
    /// avant le démarrage elles sont empilées. En mode Selected, les deux colonnes
    /// occupent l'espace restant moins la réserve inférieure.
    /// </summary>
    public void DrawParticipantsSection(float reservedBottom)
    {
        var mode = _vm.Mode;
        ImGui.TextColored(UiColors.LabelText, Strings.WhoRecordLabel);

        if (_vm.IsDuringScene)
        {
            if (UiTheme.Radio("##mode_everyone", Strings.ModeEveryoneLabel, mode == ParticipantMode.Everyone))
                _vm.SetMode(ParticipantMode.Everyone);
            ImGui.SameLine();
            if (UiTheme.Radio("##mode_selected", Strings.ModeSelectedLabel, mode == ParticipantMode.Selected))
                _vm.SetMode(ParticipantMode.Selected);
        }
        else
        {
            if (UiTheme.Radio("##mode_everyone", Strings.ModeEveryoneLabel, mode == ParticipantMode.Everyone))
                _vm.SetMode(ParticipantMode.Everyone);
            if (UiTheme.Radio("##mode_selected", Strings.ModeSelectedLabel, mode == ParticipantMode.Selected))
                _vm.SetMode(ParticipantMode.Selected);
        }

        if (mode != ParticipantMode.Selected)
            return;

        // Marge de 2 px anti-arrondi et hauteur minimale de 200 px.
        var s = ImGuiHelpers.GlobalScale;
        var columnsHeight = Math.Max(200f * s, ImGui.GetContentRegionAvail().Y - reservedBottom - 2f * s);
        DrawParticipantColumns(columnsHeight);
    }

    private void DrawParticipantColumns(float height)
    {
        var s = ImGuiHelpers.GlobalScale;
        var colWidth = (ImGui.GetContentRegionAvail().X - 14f * s) / 2f;

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.ColumnBackground);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12) * s);

        if (ImGui.BeginChild("##enrolled_col", new Vector2(colWidth, height), false, ImGuiWindowFlags.AlwaysUseWindowPadding))
            DrawEnrolledColumn();
        ImGui.EndChild();

        ImGui.SameLine(0f, 14f * s);

        if (ImGui.BeginChild("##add_col", new Vector2(colWidth, height), false, ImGuiWindowFlags.AlwaysUseWindowPadding))
            DrawAddColumn();
        ImGui.EndChild();

        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
    }

    private void DrawEnrolledColumn()
    {
        var style = ImGui.GetStyle();
        var contentHeight = ImGui.GetContentRegionAvail().Y;
        var contentWidth = ImGui.GetContentRegionAvail().X;
        var rows = _vm.EnrolledRows;

        var header = string.Format(Strings.EnrolledHeader, rows.Count);
        ImGui.TextColored(UiColors.CellTitleText, header);
        var headerHeight = ImGui.CalcTextSize(header).Y + style.ItemSpacing.Y;

        var footerHeight = ImGui.CalcTextSize(Strings.EnrolledFooterHint, false, contentWidth).Y + style.ItemSpacing.Y;

        var listHeight = Math.Max(0f, contentHeight - headerHeight - footerHeight);
        if (ImGui.BeginChild("##enrolled_list", new Vector2(0, listHeight), false))
        {
            foreach (var row in rows)
            {
                var removable = row.CanRemove && row.Speaker is not null;
                DrawPersonRow(
                    row.Speaker is not null ? $"enrolled-{row.Speaker.Key}" : "enrolled-local",
                    row.DisplayName,
                    row.World,
                    dimSuffix: null,
                    removable ? Strings.RemoveButton : null,
                    _vm.IsBusy,
                    removable ? () => _vm.Remove(row.Speaker!) : null);
            }
        }
        ImGui.EndChild();

        ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
        ImGui.TextWrapped(Strings.EnrolledFooterHint);
        ImGui.PopStyleColor();
    }

    private void DrawAddColumn()
    {
        var style = ImGui.GetStyle();
        var contentHeight = ImGui.GetContentRegionAvail().Y;
        var contentWidth = ImGui.GetContentRegionAvail().X;
        var fixedHeight = 0f;

        ImGui.TextColored(UiColors.CellTitleText, Strings.AddColumnHeader);
        fixedHeight += ImGui.CalcTextSize(Strings.AddColumnHeader).Y + style.ItemSpacing.Y;

        DrawSourceButton(CandidateSource.Spoken, Strings.SourceSpokenLabel);
        ImGui.SameLine();
        DrawSourceButton(CandidateSource.Nearby, Strings.SourceNearbyLabel);
        ImGui.SameLine();
        DrawSourceButton(CandidateSource.Party, Strings.SourcePartyLabel);
        fixedHeight += ImGui.GetFrameHeightWithSpacing();

        if (_vm.IsDuringScene && _vm.Source == CandidateSource.Spoken)
        {
            fixedHeight += ImGui.CalcTextSize(Strings.OutOfSelectionHint, false, contentWidth).Y + style.ItemSpacing.Y;
            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
            ImGui.TextWrapped(Strings.OutOfSelectionHint);
            ImGui.PopStyleColor();
        }

        var iconSize = ImGui.GetFrameHeight();
        ImGui.SetNextItemWidth(contentWidth - iconSize - style.ItemSpacing.X);
        var query = _vm.Query;
        if (ImGui.InputTextWithHint("##candidate_search", Strings.CandidateSearchHint, ref query, 100))
            _vm.Query = query;
        ImGui.SameLine();
        if (ImGuiComponents.IconButton("##refresh_candidates", FontAwesomeIcon.SyncAlt, new Vector2(iconSize)))
            _vm.RefreshCandidates();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Strings.RefreshButton);
        fixedHeight += ImGui.GetFrameHeightWithSpacing();

        var listHeight = Math.Max(0f, contentHeight - fixedHeight);
        if (ImGui.BeginChild("##candidate_list", new Vector2(0, listHeight), false))
        {
            var candidates = _vm.Candidates;
            if (candidates.Count == 0)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
                ImGui.TextUnformatted(Strings.NoCandidateLabel);
                ImGui.PopStyleColor();
            }
            else
            {
                foreach (var candidate in candidates)
                {
                    DrawPersonRow(
                        $"cand-{candidate.Speaker.Key}",
                        candidate.Speaker.Name,
                        candidate.Speaker.World,
                        candidate.Distance is not null ? $"{candidate.Distance.Value:0} m" : null,
                        Strings.AddButton,
                        _vm.IsBusy,
                        () => _vm.Add(candidate.Speaker));
                }
            }
        }
        ImGui.EndChild();
    }

    private void DrawSourceButton(CandidateSource source, string label)
    {
        var active = _vm.Source == source;
        if (active)
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.SourceActiveBackground);
        if (ImGui.Button(label))
            _vm.SelectSource(source);
        if (active)
            ImGui.PopStyleColor();
    }

    private static void DrawPersonRow(
        string id,
        string displayName,
        string? world,
        string? dimSuffix,
        string? buttonLabel,
        bool buttonDisabled,
        Action? onButton)
    {
        var style = ImGui.GetStyle();
        ImGui.PushID(id);
        var rowStart = ImGui.GetCursorScreenPos();
        var rowWidth = ImGui.GetContentRegionAvail().X;

        var buttonWidth = buttonLabel is null ? 0f : UiTheme.MeasureButtonsWidth(buttonLabel);
        var worldWidth = world is null ? 0f : ImGui.CalcTextSize(world).X + style.ItemSpacing.X;
        var suffixWidth = dimSuffix is null ? 0f : ImGui.CalcTextSize(dimSuffix).X + style.ItemSpacing.X;
        var nameWidth = rowWidth - buttonWidth - worldWidth - suffixWidth
            - (buttonLabel is null ? 0f : style.ItemSpacing.X);

        ImGui.AlignTextToFramePadding();
        var fitted = MainWindowModel.FitText(displayName, Math.Max(0f, nameWidth), t => ImGui.CalcTextSize(t).X);
        ImGui.TextUnformatted(fitted);
        if (fitted != displayName && ImGui.IsItemHovered())
            ImGui.SetTooltip(displayName);

        if (world is not null)
        {
            ImGui.SameLine();
            ImGui.TextColored(UiColors.LabelText, world);
        }
        if (dimSuffix is not null)
        {
            ImGui.SameLine();
            ImGui.TextColored(UiColors.LabelText, dimSuffix);
        }

        if (buttonLabel is not null && onButton is not null)
        {
            UiTheme.AlignRight(buttonWidth);
            UiTheme.DisabledButton(buttonLabel, buttonDisabled, onButton);
        }

        var lineY = ImGui.GetItemRectMax().Y + 2f;
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(rowStart.X, lineY),
            new Vector2(rowStart.X + rowWidth, lineY),
            ImGui.GetColorU32(ImGuiCol.Separator),
            1f);

        ImGui.PopID();
    }
}
