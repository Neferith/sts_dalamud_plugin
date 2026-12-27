using System;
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

    private static RollChoiceOption? DrawContent(
        Widgets widgets, RollChoice choice, bool enabled, string disabledReason)
    {
        var width = ContentWidth(choice);
        var left = ImGui.GetCursorPosX();
        widgets.ColoredText(choice.ActionName, UiColors.Text);
        ImGui.SameLine();
        ImGui.SetCursorPosX(left + width - ImGui.CalcTextSize(choice.Question).X);
        widgets.ColoredText(choice.Question, UiColors.LabelText);

        RollChoiceOption? clicked = null;
        for (var i = 0; i < choice.Options.Count; i++)
        {
            var option = choice.Options[i];
            if (widgets.HintButton(
                    i,
                    option.Label,
                    option.Hint,
                    UiColors.For(option.HintTone),
                    new Vector2(width, UiTheme.Scale(ButtonHeight)),
                    option.IsLast ? ButtonKind.Primary : ButtonKind.Normal,
                    enabled,
                    disabledReason))
                clicked = option;
        }

        return clicked;
    }

    private static float ContentWidth(RollChoice choice)
    {
        var gap = UiTheme.Scale(HintSpacing);
        var title = ImGui.CalcTextSize(choice.ActionName).X + gap + ImGui.CalcTextSize(choice.Question).X;
        var buttons = choice.Options.Max(option =>
            Widgets.ButtonWidth(option.Label) + gap + ImGui.CalcTextSize(option.Hint).X);
        return Math.Max(UiTheme.Scale(MinimumWidth), Math.Max(title, buttons));
    }
}
