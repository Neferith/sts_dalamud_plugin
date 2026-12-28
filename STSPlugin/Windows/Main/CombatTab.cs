using System;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Main;

/// <summary>Onglet Combat : traits à déclarer, utilisations limitées et rerolls offerts.</summary>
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
        var gifts = _plugin.GetRerollGifts();
        if (stances.Count == 0 && limits.Count == 0 && gifts.Count == 0)
        {
            Widgets.WrappedText(
                _plugin.GetActiveCharacter.Execute() is null
                    ? "Aucun personnage actif."
                    : "Ce personnage n'a ni trait à déclarer, ni utilisation limitée.",
                UiColors.MutedText,
                ImGui.GetContentRegionAvail().X);
            return;
        }

        if (stances.Count > 0)
        {
            Widgets.ColoredText("À déclarer", UiColors.LabelText);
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

        if (gifts.Count > 0)
        {
            Widgets.ColoredText("Avec un allié", UiColors.LabelText);
            DrawGift(string.Join(", ", gifts.Select(trait => trait.Name.Trim())));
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
                !IsWaiting && stance.Obstacle is null,
                stance.Obstacle ?? WaitingReason))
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
            // Un trait encore armé se décoche : c'est ce qui rend son utilisation.
            if (remaining < item.Limit.Count && !_plugin.Combat.IsArmed(item.Id))
            {
                ImGui.SameLine();
                ImGui.SetCursorPosX(undoX);
                if (Widgets.Button(UndoLabel, ButtonKind.Ghost))
                    _plugin.Combat.Undo(item);
            }

            // Déjà comptée ailleurs : un second bouton la compterait deux fois.
            if (item.IsAutomatic) return;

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

    private void DrawGift(string traitNames)
    {
        const string giveLabel = "Offrir un reroll";
        var engine = _plugin.Engine;
        var count = $"{engine.RerollsLeft} sur {engine.RerollsTotal}";
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var giveX = Right() - Widgets.ButtonWidth(giveLabel);
        var undoX = giveX - spacing - Widgets.ButtonWidth(UndoLabel);
        var countX = undoX - spacing - ImGui.CalcTextSize(count).X;

        Widgets.RowText(traitNames, UiColors.Text, countX - spacing - ImGui.GetCursorPosX());
        ImGui.SameLine();
        ImGui.SetCursorPosX(countX);
        Widgets.RowText(count, engine.RerollsLeft > 0 ? UiColors.Text : UiColors.Warning);
        if (engine.RerollsGiven > 0)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(undoX);
            if (Widgets.Button(UndoLabel + "###undo_gift", ButtonKind.Ghost, enabled: !IsWaiting, disabledReason: WaitingReason))
                engine.TakeBackReroll();
        }

        ImGui.SameLine();
        ImGui.SetCursorPosX(giveX);
        if (Widgets.Button(
                giveLabel,
                enabled: !IsWaiting && engine.RerollsLeft > 0,
                disabledReason: IsWaiting ? WaitingReason : "Plus de rerolls pour cet event."))
            engine.GiveReroll();
        Widgets.WrappedText(
            "Votre allié clique sur « Reroll reçu » de son côté.",
            UiColors.LabelText,
            ImGui.GetContentRegionAvail().X);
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
