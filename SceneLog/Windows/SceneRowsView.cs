using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SceneLog.Domain.Reading;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Dessine les lignes de la scène et garde leur état graphique : cache des
/// hauteurs et première descente en bas. Le menu du clic droit lui est fourni.
/// </summary>
internal sealed class SceneRowsView
{
    private static readonly Vector4 ColHidden = new(0.55f, 0.55f, 0.55f, 1f);

    private readonly SceneViewModel _vm;
    private readonly SceneRowMenu _menu;
    private readonly Dictionary<int, RowLayout> _layoutCache = new();
    private float _cacheWidth = -1;
    private float _cacheFont = -1;
    private int _cacheRowsVersion = -1;
    private float _totalHeight;
    private bool _firstScroll;

    /// <summary>Mise en page d'une ligne, calculée une fois et partagée mesure/dessin.</summary>
    private sealed record RowLayout(
        RowDisplayText? Display,
        string? ReasonLabel,
        float TextWidth,
        float Height,
        bool IsSeparator,
        string SeparatorText);

    /// <summary>Initialise la vue des lignes pour une scène ouverte.</summary>
    public SceneRowsView(SceneViewModel vm, SceneRowMenu menu)
    {
        _vm = vm;
        _menu = menu;
        _firstScroll = vm.IsCurrentScene;
    }

    /// <summary>Dessine la zone virtualisée des lignes.</summary>
    public void DrawRowsZone(float width, float height)
    {
        var vm = _vm;

        // AlwaysVerticalScrollbar : la largeur ne change pas quand la barre apparaît.
        // Largeur mesurée DANS le BeginChild.
        if (ImGui.BeginChild("##reader_rows", new Vector2(width, height), false, ImGuiWindowFlags.AlwaysVerticalScrollbar))
        {
            var rows = vm.VisibleRows;
            if (rows.Count == 0)
            {
                if (vm.IsLoading)
                    ImGui.TextUnformatted(Strings.LoadingLabel);
                else if (vm.LoadError is null && vm.ModificationError is null)
                    ImGui.TextUnformatted(Strings.NoRowsLabel);
            }
            else
            {
                var innerWidth = ImGui.GetContentRegionAvail().X;
                if (innerWidth > 0)
                {
                    // Mesuré avant que le nouveau contenu n'étende la zone défilable.
                    var atBottom = ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 2f;

                    EnsureHeights(vm, rows, innerWidth);
                    ImGui.Dummy(new Vector2(0, _totalHeight));

                    var scrollY = ImGui.GetScrollY();
                    var viewH = ImGui.GetWindowHeight();
                    var rowSpacing = 8f * ImGuiHelpers.GlobalScale;
                    var top = scrollY - rowSpacing;
                    var bottom = scrollY + viewH + rowSpacing;

                    var y = 0f;
                    foreach (var row in rows)
                    {
                        var layout = _layoutCache[row.PositionId];
                        var h = layout.Height;
                        if (y + h >= top && y <= bottom)
                        {
                            ImGui.SetCursorPos(new Vector2(0, y));
                            DrawRow(vm, row, layout, innerWidth, y);
                        }
                        y += h;
                    }

                    // Viser la nouvelle hauteur : ImGui la borne à l'image suivante.
                    // La demande n'est consommée que si des lignes ont été dessinées.
                    if (vm.ScrollToBottomRequested)
                    {
                        if (atBottom || _firstScroll)
                        {
                            ImGui.SetScrollY(_totalHeight);
                            _firstScroll = false;
                        }
                        vm.AcknowledgeScroll();
                    }
                }
            }
        }
        ImGui.EndChild();
    }

    private void EnsureHeights(SceneViewModel vm, List<SceneDisplayRow> rows, float width)
    {
        var font = ImGui.GetFontSize();
        if (width == _cacheWidth && font == _cacheFont && vm.RowsVersion == _cacheRowsVersion)
            return;

        _cacheWidth = width;
        _cacheFont = font;
        _cacheRowsVersion = vm.RowsVersion;
        _layoutCache.Clear();
        _totalHeight = 0;

        foreach (var row in rows)
        {
            var layout = ComputeLayout(vm, row, width);
            _layoutCache[row.PositionId] = layout;
            _totalHeight += layout.Height;
        }
    }

    private static float TimeColumnWidth()
        => ImGui.CalcTextSize("00:00").X + 8f * ImGuiHelpers.GlobalScale;

    /// <summary>
    /// Calcule la mise en page d'une ligne — unique source de vérité pour la mesure
    /// et le dessin. La largeur de texte réserve la colonne d'heure et, pour une
    /// ligne masquée, la raison afin que le texte ne passe jamais dessous.
    /// </summary>
    private RowLayout ComputeLayout(SceneViewModel vm, SceneDisplayRow row, float width)
    {
        var s = ImGuiHelpers.GlobalScale;
        var rowSpacing = 8f * s;

        if (row.IsPlaceChange && !row.IsHidden)
        {
            var separator = string.Format(Strings.PlaceChangeSeparator, row.Text);
            return new RowLayout(null, null, 0f, ImGui.GetTextLineHeight() + rowSpacing, true, separator);
        }

        var display = vm.FormatRow(row);
        var reasonLabel = display.Reason is { } reason
            ? $"({Strings.HiddenReasonLabel(reason)})"
            : null;
        var reasonWidth = reasonLabel is null ? 0f : ImGui.CalcTextSize(reasonLabel).X + 8f * s;
        var textWidth = Math.Max(0f, width - TimeColumnWidth() - reasonWidth);
        var textHeight = ImGui.CalcTextSize(display.Text, false, textWidth).Y;
        return new RowLayout(display, reasonLabel, textWidth, textHeight + rowSpacing, false, "");
    }

    private void DrawRow(SceneViewModel vm, SceneDisplayRow row, RowLayout layout, float width, float y)
    {
        var s = ImGuiHelpers.GlobalScale;
        var min = ImGui.GetCursorScreenPos();
        var max = new Vector2(min.X + width, min.Y + layout.Height);
        var hovered = ImGui.IsMouseHoveringRect(min, max);
        var menuOnRow = _menu.IsOpenOn(row.PositionId);

        if (hovered || menuOnRow)
            ImGui.GetWindowDrawList().AddRectFilled(min, max, ImGui.GetColorU32(UiColors.RowHoverBackground));

        if (layout.IsSeparator)
        {
            var size = ImGui.CalcTextSize(layout.SeparatorText);
            ImGui.GetWindowDrawList().AddText(
                new Vector2(min.X + (width - size.X) / 2f, min.Y),
                ImGui.GetColorU32(UiColors.LabelText),
                layout.SeparatorText);
        }
        else
        {
            var display = layout.Display!;
            var timeColWidth = TimeColumnWidth();

            var time = TimeZoneInfo.ConvertTime(row.At, TimeZoneInfo.Local).ToString("HH:mm");
            ImGui.GetWindowDrawList().AddText(
                new Vector2(min.X, min.Y),
                ImGui.GetColorU32(UiColors.LabelText),
                time);

            ImGui.SetCursorPos(new Vector2(timeColWidth, y));
            if (row.IsHidden)
                ImGui.PushStyleColor(ImGuiCol.Text, ColHidden);
            var scene = vm.Scene;
            UiTheme.DrawWrappedTextWithHead(
                display.Text, layout.TextWidth,
                prefix: null, prefixColor: default,
                name: scene is null ? null : display.NamePrefix,
                nameColor: scene is null ? default : SpeakerColors.For(scene, row.Speaker));
            if (row.IsHidden)
                ImGui.PopStyleColor();

            if (layout.ReasonLabel is { } reasonLabel)
            {
                var reasonWidth = ImGui.CalcTextSize(reasonLabel).X;
                ImGui.GetWindowDrawList().AddText(
                    new Vector2(min.X + width - reasonWidth, max.Y - 8f * s - ImGui.GetTextLineHeight()),
                    ImGui.GetColorU32(UiColors.LabelText),
                    reasonLabel);
            }
        }

        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            _menu.Open(row);
    }
}
