using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Recherche, tableau et menus de la bibliothèque. Les popups sont dessinées par
/// la fenêtre après l'onglet, au même niveau d'identifiants que leur ouverture.
/// </summary>
internal sealed class LibraryView
{
    private const string RenamePopupId = "##rename_scene_popup";

    private readonly LibraryViewModel _vm;
    private Scene? _renameRequested;
    private Guid? _renamingId;
    private bool _renameOpen;
    private string _renameTitle = string.Empty;
    private string _renamePlace = string.Empty;
    private Scene? _deleteRequested;
    private Guid? _deleteConfirmId;
    private string _deleteConfirmTitle = string.Empty;
    private bool _deleteModalOpen;

    /// <summary>Initialise la vue avec son view model.</summary>
    public LibraryView(LibraryViewModel vm) => _vm = vm;

    /// <summary>Dessine la recherche, le tableau et les dossiers illisibles.</summary>
    public void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        var refreshSize = ImGui.GetFrameHeight();
        var comboWidth = 170f * scale;
        var searchWidth = ImGui.GetContentRegionAvail().X
            - comboWidth - refreshSize - 2f * style.ItemSpacing.X;
        ImGui.SetNextItemWidth(searchWidth);
        var query = _vm.SearchQuery;
        if (ImGui.InputTextWithHint("##library_search", Strings.SearchHint, ref query, 100))
            _vm.SearchQuery = query;
        ImGui.SameLine();
        ImGui.SetNextItemWidth(comboWidth);
        var preset = _vm.DatePreset;
        if (ImGui.BeginCombo("##date_filter", PresetLabel(preset)))
        {
            foreach (var value in Enum.GetValues<LibraryDatePreset>())
            {
                var selected = preset == value;
                if (ImGui.Selectable(PresetLabel(value), selected))
                {
                    preset = value;
                    _vm.DatePreset = value;
                }
                if (selected)
                    ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }
        ImGui.SameLine();
        if (ImGuiComponents.IconButton("##refresh_library", FontAwesomeIcon.SyncAlt, new Vector2(refreshSize)))
            _vm.Reload();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Strings.RefreshButton);

        if (_vm.IsLoading)
            ImGui.TextUnformatted(Strings.LoadingLabel);

        var visible = _vm.VisibleScenes;
        var lineHeight = ImGui.GetTextLineHeightWithSpacing();
        var unreadableRows = Math.Min(_vm.Unreadable.Count, 4);
        var reservedHeight = _vm.Unreadable.Count > 0
            ? lineHeight + unreadableRows * lineHeight + style.ItemSpacing.Y
            : 0f;
        var avail = ImGui.GetContentRegionAvail();

        var actionsWidth = UiTheme.MeasureButtonsWidth(Strings.ReadButton, Strings.ExportButton)
            + 2f * style.ItemSpacing.X
            + ImGui.GetFrameHeight()
            + 2f * style.CellPadding.X;
        var tableFlags = ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY
            | ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.NoBordersInBody;
        if (ImGui.BeginTable("##library_table", 5, tableFlags, new Vector2(avail.X, avail.Y - reservedHeight)))
        {
            ImGui.TableSetupColumn(Strings.ColDate, ImGuiTableColumnFlags.WidthFixed, 110f * scale, 0);
            ImGui.TableSetupColumn(Strings.ColTitle, ImGuiTableColumnFlags.WidthStretch, 1f, 0);
            ImGui.TableSetupColumn(Strings.ColPlace, ImGuiTableColumnFlags.WidthStretch, 1f, 0);
            ImGui.TableSetupColumn(Strings.ColLines, ImGuiTableColumnFlags.WidthFixed, 70f * scale, 0);
            ImGui.TableSetupColumn(Strings.ColActions, ImGuiTableColumnFlags.WidthFixed, actionsWidth, 0);
            ImGui.TableHeadersRow();

            if (visible.Count == 0 && !_vm.IsLoading)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextDisabled(Strings.NoScenesLabel);
            }

            foreach (var scene in visible)
                DrawSceneRowTable(scene, scale);

            ImGui.EndTable();
        }

        if (_vm.Unreadable.Count > 0)
        {
            ImGui.TextUnformatted(Strings.UnreadableHeader);
            if (ImGui.BeginChild("##unreadable_list", new Vector2(0, unreadableRows * lineHeight), false))
            {
                foreach (var unreadable in _vm.Unreadable)
                    ImGui.TextUnformatted(string.Format(Strings.UnreadableSceneLabel, unreadable.SceneId, unreadable.Error));
            }
            ImGui.EndChild();
        }
    }

    private void DrawSceneRowTable(Scene scene, float scale)
    {
        ImGui.PushID($"scene-{scene.Id}");
        ImGui.TableNextRow();

        var style = ImGui.GetStyle();
        var local = TimeZoneInfo.ConvertTime(scene.StartedAt, TimeZoneInfo.Local);
        var isActive = _vm.IsActive(scene.Id);
        var motif = _vm.BlockedReason(scene.Id);
        var blocked = motif is not null;

        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        if (isActive)
        {
            UiTheme.DrawDot(UiColors.RecordingDot, scale);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
        }
        ImGui.TextColored(UiColors.CellDimText, local.ToString("dd/MM/yyyy"));
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(local.ToString("HH:mm"));

        ImGui.TableNextColumn();
        DrawCellText(scene.Title, UiColors.CellTitleText);
        ImGui.TableNextColumn();
        DrawCellText(scene.Place, UiColors.CellDimText);

        ImGui.TableNextColumn();
        var countText = scene.EntryCount.ToString();
        var countWidth = ImGui.CalcTextSize(countText).X;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetColumnWidth() - style.CellPadding.X - countWidth);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(countText);

        ImGui.TableNextColumn();
        if (ImGui.Button(Strings.ReadButton))
            _vm.OpenReader(scene.Id, scene.Title);
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportButton))
            _vm.OpenExport(scene.Id, scene.Title);
        ImGui.SameLine();
        DrawActionsMenu(scene, blocked, motif);

        ImGui.PopID();
    }

    private static void DrawCellText(string text, Vector4 color)
    {
        ImGui.AlignTextToFramePadding();
        var fitted = DisplayText.FitText(text, ImGui.GetContentRegionAvail().X, t => ImGui.CalcTextSize(t).X);
        ImGui.TextColored(color, fitted);
        if (fitted != text && ImGui.IsItemHovered())
            ImGui.SetTooltip(text);
    }

    private void DrawActionsMenu(Scene scene, bool blocked, string? motif)
    {
        if (ImGuiComponents.IconButton("##actions", FontAwesomeIcon.EllipsisH, new Vector2(ImGui.GetFrameHeight())))
            ImGui.OpenPopup("##actions_menu");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Strings.ActionsTooltip);

        if (ImGui.BeginPopup("##actions_menu"))
        {
            if (ImGui.MenuItem(Strings.MenuRename, false, !blocked))
            {
                _renameRequested = scene;
                ImGui.CloseCurrentPopup();
            }
            if (motif is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(motif);

            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.DangerText);
            if (ImGui.MenuItem(Strings.DeleteButton, false, !blocked))
            {
                _deleteRequested = scene;
                ImGui.CloseCurrentPopup();
            }
            ImGui.PopStyleColor();
            if (motif is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(motif);

            ImGui.EndPopup();
        }
    }

    /// <summary>
    /// Ouvre les popups demandées puis les dessine, après l'onglet et hors de tout
    /// BeginChild. L'ordre reste renommage puis suppression.
    /// </summary>
    public void DrawPopups()
    {
        var busy = _vm.IsBusy;
        if (_renameRequested is { } renameReq)
        {
            _renameRequested = null;
            _renamingId = renameReq.Id;
            _renameTitle = renameReq.Title;
            _renamePlace = renameReq.Place;
            _renameOpen = true;
            ImGui.OpenPopup(RenamePopupId);
        }
        if (_deleteRequested is { } deleteReq)
        {
            _deleteRequested = null;
            _deleteConfirmId = deleteReq.Id;
            _deleteConfirmTitle = deleteReq.Title;
            _deleteModalOpen = true;
            ImGui.OpenPopup(Strings.DeleteConfirmTitle);
        }

        DrawRenamePopup(busy);
        DrawDeleteModal(busy);
    }

    private void DrawRenamePopup(bool busy)
    {
        if (!_renameOpen)
            return;

        if (ImGui.BeginPopupModal(RenamePopupId, ref _renameOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            var scale = ImGuiHelpers.GlobalScale;
            ImGui.TextUnformatted(Strings.RenamePopupTitle);
            ImGui.TextUnformatted(Strings.TitleLabel);
            ImGui.SetNextItemWidth(260f * scale);
            ImGui.InputText("##rename_title", ref _renameTitle, 100);
            ImGui.TextUnformatted(Strings.PlaceLabel);
            ImGui.SetNextItemWidth(260f * scale);
            ImGui.InputText("##rename_place", ref _renamePlace, 100);

            UiTheme.DisabledButton(Strings.ValidateButton, busy, () =>
            {
                var id = _renamingId;
                var title = _renameTitle;
                var place = _renamePlace;
                _renameOpen = false;
                _renamingId = null;
                ImGui.CloseCurrentPopup();
                if (id is not null)
                    _vm.Rename(id.Value, title, place);
            });
            ImGui.SameLine();
            if (ImGui.Button(Strings.CancelButton))
            {
                _renameOpen = false;
                _renamingId = null;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
    }

    private void DrawDeleteModal(bool busy)
    {
        if (_deleteConfirmId is not { } deleteId)
            return;

        if (ImGui.BeginPopupModal(Strings.DeleteConfirmTitle, ref _deleteModalOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextWrapped(string.Format(Strings.DeleteConfirmText, _deleteConfirmTitle));

            UiTheme.DisabledButton(Strings.ConfirmButton, busy, () =>
            {
                _deleteModalOpen = false;
                _deleteConfirmId = null;
                ImGui.CloseCurrentPopup();
                _vm.Delete(deleteId);
            });
            ImGui.SameLine();
            if (ImGui.Button(Strings.CancelButton))
            {
                _deleteModalOpen = false;
                _deleteConfirmId = null;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
        else if (!_deleteModalOpen)
        {
            _deleteConfirmId = null;
        }
    }

    private static string PresetLabel(LibraryDatePreset preset) => preset switch
    {
        LibraryDatePreset.All => Strings.PresetAll,
        LibraryDatePreset.Last7Days => Strings.Preset7Days,
        LibraryDatePreset.Last30Days => Strings.Preset30Days,
        _ => preset.ToString(),
    };
}
