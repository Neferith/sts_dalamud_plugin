using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using STSPlugin.Presentation;

namespace STSPlugin.Windows.Ui;

/// <summary>Petite fenêtre qui demande quel jet lancer, ouverte sous la souris.</summary>
internal sealed class RollChoicePopup
{
    private const string PopupId = "##roll_choice";
    private const float ButtonHeight = 36f;
    private const float MinimumWidth = 260f;
    private const float HintSpacing = 24f;

    private RollChoice? _choice;
    private bool _openRequested;

    /// <summary>Pose une question au prochain dessin.</summary>
    /// <param name="choice">Question et jets possibles.</param>
    internal void Open(RollChoice choice)
    {
        _choice = choice;
        _openRequested = true;
    }

    /// <summary>Dessine la question. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="enabled">Indique si un jet peut partir.</param>
    /// <param name="disabledReason">Raison affichée en infobulle sinon.</param>
    /// <returns>Le jet qui vient d'être cliqué, ou null.</returns>
    internal RollChoiceOption? Draw(Widgets widgets, bool enabled, string disabledReason)
    {
        if (_choice is not { } choice)
            return null;

        if (_openRequested)
        {
            _openRequested = false;
            ImGui.OpenPopup(PopupId);
        }

        if (!ImGui.BeginPopup(PopupId))
        {
            _choice = null;
            return null;
        }

        try
        {
            var clicked = DrawContent(widgets, choice, enabled, disabledReason);
            if (clicked is not null)
                ImGui.CloseCurrentPopup();
            return clicked;
        }
        finally
        {
            ImGui.EndPopup();
        }
    }

    private RollChoiceOption? DrawContent(Widgets widgets, RollChoice choice, bool enabled, string disabledReason)
    {
        var labelWidth = SettingLabelWidth(choice);
        var width = ContentWidth(choice, labelWidth);
        DrawTitle(widgets, choice, width);
        foreach (var setting in choice.Settings)
            DrawSetting(widgets, choice, setting, labelWidth, width);
        if (choice.Settings.Count > 0)
            widgets.ColoredText(choice.Question, UiColors.LabelText);

        var columns = Columns(choice);
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var size = new Vector2((width - spacing * (columns - 1)) / columns, UiTheme.Scale(ButtonHeight));
        RollChoiceOption? clicked = null;
        for (var i = 0; i < choice.Options.Count; i++)
        {
            var option = choice.Options[i];
            if (i % columns > 0)
                ImGui.SameLine();
            if (widgets.HintButton(
                    i,
                    option.Label,
                    option.Hint,
                    UiColors.For(option.HintTone),
                    size,
                    option.IsLast ? ButtonKind.Primary : ButtonKind.Normal,
                    enabled,
                    disabledReason))
                clicked = option;
        }

        return clicked;
    }

    private static void DrawTitle(Widgets widgets, RollChoice choice, float width)
    {
        var left = ImGui.GetCursorPosX();
        widgets.ColoredText(choice.ActionName, UiColors.Text);
        if (choice.Settings.Count > 0)
            return;

        ImGui.SameLine();
        ImGui.SetCursorPosX(left + width - ImGui.CalcTextSize(choice.Question).X);
        widgets.ColoredText(choice.Question, UiColors.LabelText);
    }

    private void DrawSetting(Widgets widgets, RollChoice choice, RollSetting setting, float labelWidth, float width)
    {
        var left = ImGui.GetCursorPosX();
        widgets.RowText(setting.Name, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(left + labelWidth);
        var selected = setting.Selected;
        if (widgets.SegmentedChoice(setting.CharacteristicId, setting.Labels, ref selected, width - labelWidth))
            _choice = choice.Select(setting, selected);
    }

    private static int Columns(RollChoice choice) => choice.IsLong ? 2 : 1;

    private static float SettingLabelWidth(RollChoice choice)
        => choice.Settings.Count == 0
            ? 0f
            : choice.Settings.Max(setting => ImGui.CalcTextSize(setting.Name).X) + UiTheme.Scale(HintSpacing);

    private static float ContentWidth(RollChoice choice, float labelWidth)
    {
        var gap = UiTheme.Scale(HintSpacing);
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var title = ImGui.CalcTextSize(choice.ActionName).X + gap + ImGui.CalcTextSize(choice.Question).X;
        var settings = choice.Settings
            .Select(setting => labelWidth
                + setting.Labels.Max(Widgets.ButtonWidth) * setting.Labels.Count
                + spacing * (setting.Labels.Count - 1))
            .DefaultIfEmpty(0f)
            .Max();
        var buttons = choice.Options.Max(option =>
            Widgets.ButtonWidth(option.Label) + gap + ImGui.CalcTextSize(option.Hint).X);
        var columns = Columns(choice);
        return new[] { UiTheme.Scale(MinimumWidth), title, settings, buttons * columns + spacing * (columns - 1) }.Max();
    }
}
