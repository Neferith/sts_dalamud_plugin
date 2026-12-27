using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows;

/// <summary>Barre de raccourcis flottante : actions choisies du personnage actif et dernier résultat.</summary>
public class QuickbarWindow : StsWindow, IDisposable
{
    private const string RerollLabel = "Reroll";
    private const string WaitingReason = "En attente du /random.";

    private readonly Plugin _plugin;
    private readonly RollChoicePopup _choicePopup = new();

    /// <summary>Crée la barre.</summary>
    /// <param name="plugin">Plugin qui porte le moteur et les use cases.</param>
    public QuickbarWindow(Plugin plugin)
        : base("STS — Raccourcis##sts_quickbar")
    {
        _plugin = plugin;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(260, 118),
            MaximumSize = new Vector2(1000, 800),
        };
        Size = new Vector2(480, 200);
        SizeCondition = ImGuiCond.FirstUseEver;

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Cog,
            IconOffset = new Vector2(2f, 1f),
            ShowTooltip = () => ImGui.SetTooltip("Choisir les actions"),
            Click = _ => plugin.OpenActionPicker(),
        });
    }

    private Widgets Widgets => _plugin.Widgets;

    /// <inheritdoc/>
    public void Dispose() { }

    /// <inheritdoc/>
    protected override void DrawContent()
    {
        if (_plugin.GetActiveCharacter.Execute() is not { } active)
        {
            Widgets.ColoredText("Aucun personnage actif.", UiColors.MutedText);
            return;
        }

        DrawActions(_plugin.GetActionsForCharacter.Execute(active));
        DrawFooter(active);

        if (_choicePopup.Draw(Widgets, _plugin.Engine.State != EngineState.WaitingDice, WaitingReason) is { } option)
            _plugin.StartChosenRoll(option);
    }

    private void DrawActions(IReadOnlyList<RollAction> actions)
    {
        if (actions.Count == 0)
        {
            Widgets.ColoredText("Aucune action disponible.", UiColors.MutedText);
            return;
        }

        // Lu une seule fois : le clic change l'état pendant le dessin de la liste.
        var waiting = _plugin.Engine.State == EngineState.WaitingDice;
        var available = ImGui.GetContentRegionAvail().X;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var used = 0f;
        for (var i = 0; i < actions.Count; i++)
        {
            var label = _plugin.GetActionLabel(actions[i]);
            var width = Math.Min(Widgets.ButtonWidth(label), available);
            if (i > 0 && WidgetLayout.FitsOnLine(used, width, spacing, available))
            {
                ImGui.SameLine();
                used += spacing + width;
            }
            else
            {
                used = width;
            }

            if (Widgets.ListButton("action_" + actions[i].Id, label, width, !waiting, WaitingReason)
                && _plugin.RequestRoll(actions[i]) is { } choice)
                _choicePopup.Open(choice);
        }
    }

    private void DrawFooter(Character active)
    {
        // Collé en bas de la fenêtre s'il reste de la place, sinon à la suite des actions.
        var free = ImGui.GetContentRegionAvail().Y - UiTheme.Scale(32f);
        if (free > 0f)
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + free);

        var input = _plugin.DiceCardInput;
        var card = DiceCardModel.Create(input);
        var status = DiceCardModel.Summarize(input);
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var x = ImGui.GetCursorPosX();
        var buttonX = x + ImGui.GetContentRegionAvail().X - Widgets.ButtonWidth(RerollLabel);
        var statusX = status is null ? buttonX : buttonX - spacing - ImGui.CalcTextSize(status.Text).X;

        Widgets.RowText(
            $"{active.Name}, rerolls {input.RerollsLeft} sur {input.RerollsTotal}",
            UiColors.LabelText,
            statusX - spacing - x);
        if (status is not null)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(statusX);
            Widgets.RowText(status.Text, UiColors.For(status.Tone));
        }

        ImGui.SameLine();
        ImGui.SetCursorPosX(buttonX);
        if (Widgets.Button(RerollLabel, enabled: card.CanReroll, disabledReason: card.RerollDisabledReason))
            _plugin.StartReroll();
    }
}
