using System;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Main;

/// <summary>Onglet Combat : postures à déclarer et utilisations limitées.</summary>
internal sealed class CombatTab
{
    private const string WaitingReason = "En attente du /random.";
    private const string NewCombatLabel = "Nouveau combat";
    private const string UseLabel = "Utiliser";
    private const string UndoLabel = "Annuler";
    private const float DescriptionIndent = 28f;

    private readonly Plugin _plugin;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte le personnage actif et son combat.</param>
    internal CombatTab(Plugin plugin)
    {
        _plugin = plugin;
    }

    private Widgets Widgets => _plugin.Widgets;

    private bool IsWaiting => _plugin.Engine.State == EngineState.WaitingDice;

    /// <summary>Dessine l'onglet.</summary>
    internal void Draw()
    {
        var stances = _plugin.GetStances();
        var limits = _plugin.GetLimitedUses();
        if (stances.Count == 0 && limits.Count == 0)
        {
            Widgets.WrappedText(
                _plugin.GetActiveCharacter.Execute() is null
                    ? "Aucun personnage actif."
                    : "Ce personnage n'a ni posture à déclarer, ni utilisation limitée.",
                UiColors.MutedText,
                ImGui.GetContentRegionAvail().X);
            return;
        }

        if (stances.Count > 0)
        {
            Widgets.ColoredText("Postures", UiColors.LabelText);
            foreach (var stance in stances)
                DrawStance(stance);
            ImGui.Separator();
        }

        if (limits.Count > 0)
        {
            Widgets.ColoredText("Utilisations limitées", UiColors.LabelText);
            foreach (var item in limits)
                DrawLimit(item);
            ImGui.Separator();
        }

        DrawFooter();
    }

    private void DrawStance(StanceRow stance)
    {
        var right = Right();
        var stateWidth = ImGui.CalcTextSize(stance.State).X;
        var isActive = stance.IsActive;
        if (Widgets.Checkbox(
                "stance_" + stance.TraitId,
                stance.Label,
                ref isActive,
                ImGui.GetContentRegionAvail().X - stateWidth - ImGui.GetStyle().ItemSpacing.X,
                !IsWaiting,
                WaitingReason))
            _plugin.SetStance(stance.TraitId, isActive);
        if (stance.State.Length > 0)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(right - stateWidth);
            Widgets.ColoredText(stance.State, UiColors.For(stance.Tone));
        }

        var indent = UiTheme.Scale(DescriptionIndent);
        ImGui.Indent(indent);
        Widgets.WrappedText(stance.Description, UiColors.LabelText, ImGui.GetContentRegionAvail().X);
        ImGui.Unindent(indent);
    }

    private void DrawLimit(LimitedUse item)
    {
        var remaining = _plugin.Combat.Remaining(item);
        var count = $"{remaining} sur {item.Limit.Count}";
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var useX = Right() - Widgets.ButtonWidth(UseLabel);
        // La place d'« Annuler » est gardée : le compte ne bouge pas quand le bouton apparaît.
        var undoX = useX - spacing - Widgets.ButtonWidth(UndoLabel);
        var countX = undoX - spacing - ImGui.CalcTextSize(count).X;
        var period = item.Limit.PeriodLabel;
        var periodWidth = ImGui.CalcTextSize(period).X;

        ImGui.PushID(item.Id);
        try
        {
            Widgets.RowText(item.Name, UiColors.Text, countX - periodWidth - 2f * spacing - ImGui.GetCursorPosX());
            ImGui.SameLine();
            Widgets.RowText(period, UiColors.MutedText);
            ImGui.SameLine();
            ImGui.SetCursorPosX(countX);
            Widgets.RowText(count, remaining > 0 ? UiColors.Text : UiColors.Warning);
            if (remaining < item.Limit.Count)
            {
                ImGui.SameLine();
                ImGui.SetCursorPosX(undoX);
                if (Widgets.Button(UndoLabel, ButtonKind.Ghost))
                    _plugin.Combat.Undo(item);
            }

            // Une posture se compte quand on l'active : un second bouton la compterait deux fois.
            if (item.IsStance) return;

            ImGui.SameLine();
            ImGui.SetCursorPosX(useX);
            if (Widgets.Button(UseLabel, enabled: remaining > 0, disabledReason: "Plus d'utilisation à compter."))
                _plugin.Combat.Use(item);
        }
        finally
        {
            ImGui.PopID();
        }
    }

    private void DrawFooter()
    {
        var buttonX = Right() - Widgets.ButtonWidth(NewCombatLabel);
        Widgets.RowText(
            "Garde les rerolls et les limites par event.",
            UiColors.MutedText,
            buttonX - ImGui.GetStyle().ItemSpacing.X - ImGui.GetCursorPosX());
        ImGui.SameLine();
        ImGui.SetCursorPosX(buttonX);
        if (Widgets.Button(NewCombatLabel, enabled: !IsWaiting, disabledReason: WaitingReason))
            _plugin.StartCombat();
    }

    private static float Right() => ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
}
