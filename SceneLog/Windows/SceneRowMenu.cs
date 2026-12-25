using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SceneLog.Domain.Reading;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.Windows;

/// <summary>Menu contextuel et popup de renommage d'une ligne, avec état graphique et identité du clic conservés.</summary>
internal sealed class SceneRowMenu
{
    private const string RenamePopupId = "##rename_alias";

    private readonly SceneViewModel _vm;

    private bool _menuOpen;
    private bool _menuRequested;
    private string _menuPopupId = "";
    private IReadOnlyList<int> _menuSourceIds = [];
    private bool _menuIsHidden;
    private bool _menuIsShortened;
    private bool _menuHasManual;
    private string? _menuSpeakerKey;
    private bool _menuSpeakerExcluded;
    private int _menuPositionId = -1;
    private string _menuDisplayName = "";

    private bool _renameOpen;
    private bool _renameRequested;
    private bool _renameFocusPending;
    private string? _renameSpeakerKey;
    private string _renameSpeakerName = "";
    private string? _renameSpeakerWorld;
    private string _renameDisplayName = "";
    private string _renameDraft = "";

    /// <summary>Initialise le menu pour une scène ouverte.</summary>
    public SceneRowMenu(SceneViewModel vm)
    {
        _vm = vm;
    }

    /// <summary>Capture les Ids et le locuteur du clic, puis diffère l'ouverture de la popup au niveau de la fenêtre.</summary>
    public void Open(SceneDisplayRow row)
    {
        var vm = _vm;
        if (vm.Scene is not { } scene)
            return;

        _menuSourceIds = row.SourceIds;
        _menuIsHidden = row.IsHidden;
        _menuIsShortened = row.IsShortened;
        _menuSpeakerKey = row.Speaker?.Key;
        _menuSpeakerExcluded = row.Speaker is not null && scene.ExcludedSpeakers.Contains(row.Speaker.Key);
        _menuDisplayName = row.DisplayName;
        _renameSpeakerName = row.Speaker?.Name ?? row.DisplayName;
        _renameSpeakerWorld = row.Speaker?.World;
        _menuHasManual = row.SourceIds.Any(id => scene.Overrides.ContainsKey(id));
        _menuPositionId = row.PositionId;
        _menuPopupId = $"##rowmenu_{row.PositionId}";
        _menuOpen = true;
        _menuRequested = true;
    }

    /// <summary>Indique si le menu ouvert concerne la ligne à surligner.</summary>
    public bool IsOpenOn(int positionId) => _menuOpen && _menuPositionId == positionId;

    /// <summary>Ouvre le menu puis dessine la popup de renommage au niveau de la fenêtre, hors de tout BeginChild.</summary>
    public void Draw()
    {
        var vm = _vm;
        OpenPendingRowMenu();
        DrawRowMenu(vm);
        DrawRenamePopup(vm);
    }

    private void OpenPendingRowMenu()
    {
        if (!_menuRequested)
            return;
        _menuRequested = false;
        ImGui.OpenPopup(_menuPopupId);
    }

    private void DrawRowMenu(SceneViewModel vm)
    {
        if (!_menuOpen)
            return;

        if (ImGui.BeginPopup(_menuPopupId))
        {
            var busy = vm.IsBusy;
            var clicked = false;
            var ids = _menuSourceIds;
            var speakerKey = _menuSpeakerKey;

            if (!_menuIsHidden)
            {
                clicked |= MenuItemAction(Strings.MenuHideLine, busy, () => vm.HideLines(ids));
                if (_menuIsShortened)
                {
                    clicked |= MenuItemAction(
                        Strings.MenuShowOriginalText, busy, () => vm.ShowLines(ids));
                }
            }
            else
            {
                clicked |= MenuItemAction(Strings.MenuShowLine, busy, () => vm.ShowLines(ids));
            }

            if (_menuHasManual)
                clicked |= MenuItemAction(Strings.MenuAutoChoice, busy, () => vm.ResetLines(ids));

            if (speakerKey is not null)
            {
                var personLabel = string.Format(
                    _menuSpeakerExcluded ? Strings.MenuShowPersonFormat : Strings.MenuHidePersonFormat,
                    _menuDisplayName);
                var nowVisible = _menuSpeakerExcluded;
                clicked |= MenuItemAction(personLabel, busy, () => vm.SetPersonVisible(speakerKey, nowVisible));

                if (ImGui.MenuItem(string.Format(Strings.MenuAliasPersonFormat, _menuDisplayName), false, !busy))
                {
                    // Ouvrir la popup après EndPopup, au même niveau que BeginPopupModal.
                    _renameRequested = true;
                    _renameSpeakerKey = speakerKey;
                    _renameDisplayName = _menuDisplayName;
                    _menuOpen = false;
                    ImGui.CloseCurrentPopup();
                }
            }

            if (clicked)
            {
                _menuOpen = false;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
        else
        {
            _menuOpen = false;
        }
    }

    private static bool MenuItemAction(string label, bool busy, Action action)
    {
        if (ImGui.MenuItem(label, false, !busy))
        {
            action();
            return true;
        }
        return false;
    }

    private void DrawRenamePopup(SceneViewModel vm)
    {
        if (_renameRequested)
        {
            _renameRequested = false;
            if (_renameSpeakerKey is { } key)
            {
                _renameDraft = vm.Scene is not null
                    && vm.Scene.Aliases.TryGetValue(key, out var alias)
                    ? alias
                    : _renameDisplayName;
                _renameOpen = true;
                _renameFocusPending = true;
                ImGui.OpenPopup(RenamePopupId);
            }
        }

        if (!_renameOpen)
            return;

        if (ImGui.BeginPopupModal(RenamePopupId, ref _renameOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextUnformatted(Strings.RenameAliasTitle);

            var who = _renameSpeakerWorld is null
                ? _renameSpeakerName
                : $"{_renameSpeakerName} ({_renameSpeakerWorld})";
            ImGui.TextColored(UiColors.LabelText, who);

            var busy = vm.IsBusy;
            var validate = false;

            if (_renameFocusPending)
            {
                ImGui.SetKeyboardFocusHere();
                _renameFocusPending = false;
            }
            ImGui.SetNextItemWidth(260f * ImGuiHelpers.GlobalScale);
            if (ImGui.InputText(Strings.AliasLabel, ref _renameDraft, 100, ImGuiInputTextFlags.EnterReturnsTrue))
                validate = true;

            if (ImGui.IsKeyPressed(ImGuiKey.Escape))
            {
                _renameOpen = false;
                ImGui.CloseCurrentPopup();
            }
            else
            {
                if (!busy && ImGui.Button(Strings.ValidateButton))
                    validate = true;
                ImGui.SameLine();
                if (ImGui.Button(Strings.CancelButton))
                {
                    _renameOpen = false;
                    ImGui.CloseCurrentPopup();
                }

                if (validate && !busy)
                {
                    var key = _renameSpeakerKey;
                    var draft = _renameDraft;
                    _renameOpen = false;
                    ImGui.CloseCurrentPopup();
                    if (key is not null)
                        vm.SaveAlias(key, draft);
                }
            }
            ImGui.EndPopup();
        }
        else if (!_renameOpen)
        {
            _renameFocusPending = false;
        }
    }
}
