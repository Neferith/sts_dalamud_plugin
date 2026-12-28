using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Main;

/// <summary>Onglet Dés : personnage actif, résultat, réglages du jet et actions.</summary>
internal sealed class DiceTab
{
    private const string WaitingReason = "En attente du /random.";
    private const float CardHeight = 222f;
    private const float DieSize = 56f;
    private const float LabelWidth = 76f;
    private const int ActionColumns = 2;

    // Même ordre que RollMode.
    private static readonly string[] ModeLabels = ["Normal", "Avantage", "Désavantage"];

    private readonly Plugin _plugin;
    private readonly Action _showCharacters;
    private readonly NewEventPopup _newEventPopup = new();
    private readonly RollChoicePopup _choicePopup = new();

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte le moteur et les use cases.</param>
    /// <param name="showCharacters">Passage à l'onglet Personnages.</param>
    internal DiceTab(Plugin plugin, Action showCharacters)
    {
        _plugin = plugin;
        _showCharacters = showCharacters;
    }

    private StsEngine Engine => _plugin.Engine;

    private Widgets Widgets => _plugin.Widgets;

    private bool IsWaiting => Engine.State == EngineState.WaitingDice;

    /// <summary>Dessine l'onglet.</summary>
    internal void Draw()
    {
        if (_plugin.GetActiveCharacter.Execute() is not { } active)
        {
            DrawNoCharacter();
            return;
        }

        DrawCharacter(active);
        DrawCard();
        DrawMode();
        DrawModifier();
        DrawBonus();
        DrawStances();
        DrawWeaponWarning(active);
        DrawFreeRoll();
        ImGui.Separator();
        DrawActions(active);
        ImGui.Spacing();
        DrawFooter();
    }

    /// <summary>Dessine le choix du jet et la confirmation. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    internal void DrawPopups()
    {
        if (_choicePopup.Draw(Widgets, _plugin.LaunchObstacle is null, _plugin.LaunchObstacle ?? string.Empty) is { } option)
            _plugin.StartChosenRoll(option);

        if (_newEventPopup.Draw(Widgets, !IsWaiting, WaitingReason) is { } newEvent)
            _plugin.StartEvent(newEvent);
    }

    private void DrawNoCharacter()
    {
        ImGui.TextUnformatted("Aucun personnage actif");
        Widgets.WrappedText(
            "Le palier, les rerolls et les traits viennent de votre fiche. Choisissez qui vous jouez.",
            UiColors.LabelText,
            ImGui.GetContentRegionAvail().X);
        if (Widgets.Button("Choisir un personnage", ButtonKind.Primary))
            _showCharacters();
    }

    private void DrawCharacter(Character active)
    {
        const string openLabel = "Ouvrir la fiche";
        CharacterHeader.Draw(_plugin, active, Widgets.ButtonWidth(openLabel), () =>
        {
            if (Widgets.Button(openLabel))
                _plugin.OpenSheet(active.Id);
        });
    }

    private void DrawCard()
    {
        var card = DiceCardModel.Create(_plugin.DiceCardInput);

        Widgets.Card("dice_card", UiTheme.Scale(CardHeight), () => DrawCardContent(card));
    }

    private void DrawCardContent(DiceCardModel card)
    {
        var start = ImGui.GetCursorPos();
        var width = ImGui.GetContentRegionAvail().X;
        var spacing = ImGui.GetStyle().ItemSpacing;

        DrawCardTitle(card, start, width);

        var diceTop = ImGui.GetCursorPosY();
        for (var i = 0; i < card.Dice.Count; i++)
        {
            if (i > 0)
                ImGui.SameLine();
            Widgets.Die(
                card.Dice[i].Text,
                card.Dice[i].Succeeded,
                card.IsWaiting ? WaitingWave.Intensity(ImGui.GetTime(), i) : 0f);
        }

        ImGui.SameLine(0f, UiTheme.Scale(20f));
        DrawBesideDice(card, diceTop, start.X + width - ImGui.GetCursorPosX());

        ImGui.SetCursorPos(new Vector2(start.X, diceTop + UiTheme.Scale(DieSize) + spacing.Y));
        DrawCardDetails(card, width);

        ImGui.SetCursorPos(new Vector2(start.X, ImGui.GetWindowHeight() - UiTheme.Scale(12f + 32f)));
        var buttonWidth = card.ReplacementLabel is null ? width : WidgetLayout.SegmentedButtonWidth(width, 2, spacing.X);
        if (Widgets.Button(
                card.RerollLabel + "###reroll",
                ButtonKind.Primary,
                new Vector2(buttonWidth, UiTheme.Scale(32f)),
                card.CanReroll,
                card.RerollDisabledReason))
            _plugin.StartReroll();
        if (card.ReplacementLabel is not { } replacement)
            return;

        ImGui.SameLine();
        if (Widgets.Button(replacement + "###replacement", ButtonKind.Primary, new Vector2(buttonWidth, UiTheme.Scale(32f)), card.CanReplace))
            _plugin.StartReplacement();
    }

    private void DrawCardTitle(DiceCardModel card, Vector2 start, float width)
    {
        const string label = "Palier";
        var palier = $"{card.Palier}+";
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var palierWidth = ImGui.CalcTextSize(label).X + spacing + ImGui.CalcTextSize(palier).X;

        Widgets.SingleLineText(card.Title.Text, UiColors.For(card.Title.Tone), width - palierWidth - spacing);
        ImGui.SameLine();
        ImGui.SetCursorPosX(start.X + width - palierWidth);
        Widgets.ColoredText(label, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.TextUnformatted(palier);
    }

    private void DrawBesideDice(DiceCardModel card, float top, float width)
    {
        if (card.Successes is { } successes)
        {
            Widgets.LargeText(successes.Text, UiColors.For(successes.Tone), width, UiTheme.Scale(DieSize));
            return;
        }

        var x = ImGui.GetCursorPosX();
        var gap = UiTheme.Scale(2f);
        var heights = card.Messages.Select(message => ImGui.CalcTextSize(message.Text, false, width).Y).ToList();
        var total = heights.Sum() + gap * Math.Max(0, heights.Count - 1);
        var y = top + Math.Max(0f, (UiTheme.Scale(DieSize) - total) / 2f);
        for (var i = 0; i < card.Messages.Count; i++)
        {
            ImGui.SetCursorPos(new Vector2(x, y));
            Widgets.WrappedText(card.Messages[i].Text, UiColors.For(card.Messages[i].Tone), width);
            y += heights[i] + gap;
        }
    }

    private void DrawCardDetails(DiceCardModel card, float width)
    {
        ImGui.PushStyleVar(
            ImGuiStyleVar.ItemSpacing,
            new Vector2(ImGui.GetStyle().ItemSpacing.X, UiTheme.Scale(2f)));
        try
        {
            if (card.TraitLine is { } traitLine)
                Widgets.SingleLineText(traitLine, UiColors.Text, width);
            if (card.TraitNames is { } traitNames)
                Widgets.SingleLineText(traitNames, UiColors.LabelText, width);
            if (card.ModeLine is { } modeLine)
                Widgets.SingleLineText(modeLine, UiColors.MutedText, width);
        }
        finally
        {
            ImGui.PopStyleVar();
        }
    }

    private void DrawMode()
    {
        Widgets.RowLabel("Mode", LabelWidth);
        var selected = (int)Engine.Mode;
        if (Widgets.SegmentedChoice("mode", ModeLabels, ref selected))
            Engine.Mode = (RollMode)selected;
    }

    private void DrawModifier()
    {
        Widgets.RowLabel("Modif MJ", LabelWidth);
        var modifier = Engine.Modifier;
        if (Widgets.Counter("modifier", ref modifier, -3, 3, RollDisplay.Signed))
            Engine.Modifier = modifier;

        ImGui.SameLine();
        Widgets.RowText(
            RollDisplay.ModifierHint(modifier, Engine.CurrentRank.Palier, Engine.BasePalier),
            UiColors.MutedText);
    }

    /// <summary>Ce que le joueur ajoute lui-même au jet : réussites données par un allié ou comptées à la main, reroll reçu.</summary>
    private void DrawBonus()
    {
        const string receivedLabel = "Reroll reçu";
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        Widgets.RowLabel("Bonus", LabelWidth);
        var bonus = Engine.SuccessBonus;
        if (Widgets.Counter("bonus", ref bonus, 0, StsEngine.MaxSuccessBonus, RollDisplay.Signed) && !IsWaiting)
            Engine.SuccessBonus = bonus;

        ImGui.SameLine();
        Widgets.RowText(bonus == 1 ? "réussite" : "réussites", UiColors.MutedText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - Widgets.ButtonWidth(receivedLabel));
        var isReceived = Engine.HasReceivedReroll;
        if (Widgets.Button(
                receivedLabel,
                isReceived ? ButtonKind.Primary : ButtonKind.Ghost,
                enabled: !IsWaiting && Engine.LastResult is { Replacement: null },
                disabledReason: IsWaiting ? WaitingReason : "Lancez d'abord les dés : ce reroll vaut pour le jet affiché."))
            Engine.SetReceivedReroll(!isReceived);
    }

    private void DrawStances()
    {
        var stances = _plugin.GetStances();
        if (stances.Count == 0)
            return;

        Widgets.RowLabel("Déclarer", LabelWidth);
        var left = ImGui.GetCursorPosX();
        var right = left + ImGui.GetContentRegionAvail().X;
        var top = ImGui.GetCursorPosY() + UiTheme.Scale(6f);
        var gap = UiTheme.Scale(16f);
        var x = left;
        foreach (var stance in stances)
        {
            // La case de 20 px, l'espace, puis le libellé.
            var label = stance.IsArmed ? $"{stance.Label} (prochain jet)" : stance.Label;
            var width = UiTheme.Scale(20f) + ImGui.GetStyle().ItemSpacing.X + ImGui.CalcTextSize(label).X;
            if (x > left && x + width > right)
            {
                x = left;
                top += UiTheme.Scale(28f);
            }

            ImGui.SetCursorPos(new Vector2(x, top));
            var isActive = stance.IsActive;
            if (Widgets.Checkbox(
                    "stance_" + stance.TraitId,
                    label,
                    ref isActive,
                    right - x,
                    !IsWaiting && stance.Obstacle is null,
                    stance.Obstacle ?? WaitingReason))
                _plugin.SetStance(stance.TraitId, isActive);
            x += width + gap;
        }

        // Garde la hauteur d'une ligne de bouton.
        ImGui.SetCursorPosY(top + UiTheme.Scale(26f) + ImGui.GetStyle().ItemSpacing.Y);
    }

    private void DrawWeaponWarning(Character active)
    {
        if (_plugin.GetSkills(active).HasMasteredWeapon)
            return;

        const string inventoryLabel = "Inventaire";
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        var isTraining = _plugin.IsTraining;
        Widgets.WrappedText(
            isTraining
                ? "Entraînement : palier normal, même sans arme maîtrisée."
                : "Attaque et défense au palier 8 : aucune arme maîtrisée en main.",
            isTraining ? UiColors.MutedText : UiColors.Warning,
            ImGui.GetContentRegionAvail().X);

        // La case fait 20 px, le bouton 32.
        var top = ImGui.GetCursorPosY();
        ImGui.SetCursorPosY(top + UiTheme.Scale(6f));
        if (Widgets.Checkbox("training", "Entraînement", ref isTraining))
            _plugin.IsTraining = isTraining;
        ImGui.SameLine();
        ImGui.SetCursorPos(new Vector2(right - Widgets.ButtonWidth(inventoryLabel), top));
        if (Widgets.Button(inventoryLabel))
            _plugin.OpenInventory(active.Id);
    }

    private void DrawActions(Character active)
    {
        const string chooseLabel = "Choisir…";
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        Widgets.RowText("Mes actions", UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - Widgets.ButtonWidth(chooseLabel));
        if (Widgets.Button(chooseLabel, ButtonKind.Ghost))
            _plugin.OpenActionPicker();

        var actions = _plugin.GetActionsForCharacter.Execute(active);
        if (actions.Count == 0)
        {
            Widgets.ColoredText("Aucune action disponible.", UiColors.MutedText);
            return;
        }

        // Lu une seule fois : le clic change l'état pendant le dessin de la liste.
        var obstacle = _plugin.LaunchObstacle;
        var width = WidgetLayout.SegmentedButtonWidth(
            ImGui.GetContentRegionAvail().X,
            ActionColumns,
            ImGui.GetStyle().ItemSpacing.X);
        for (var i = 0; i < actions.Count; i++)
        {
            if (i % ActionColumns != 0)
                ImGui.SameLine();
            if (Widgets.ListButton(
                    "action_" + actions[i].Id,
                    _plugin.GetActionLabel(actions[i]),
                    width,
                    obstacle is null,
                    obstacle)
                && _plugin.RequestRoll(actions[i]) is { } choice)
                _choicePopup.Open(choice);
        }
    }

    private void DrawFreeRoll()
    {
        if (Widgets.Button(
                "Jet libre, sans action",
                ButtonKind.Primary,
                new Vector2(ImGui.GetContentRegionAvail().X, UiTheme.Scale(36f)),
                _plugin.LaunchObstacle is null,
                _plugin.LaunchObstacle))
            _plugin.StartRoll(null);
    }

    private void DrawFooter()
    {
        const string newEventLabel = "Nouvel event…";
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        var description = _plugin.EventDescription;
        Widgets.RowText(
            $"Rerolls : {Engine.RerollsLeft} sur {Engine.RerollsTotal}{(Engine.HasReceivedReroll ? ", +1 reçu" : string.Empty)}"
                + (description.Length == 0 ? string.Empty : $" · {description}"),
            UiColors.MutedText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - Widgets.ButtonWidth(newEventLabel));
        if (Widgets.Button(newEventLabel, enabled: !IsWaiting, disabledReason: WaitingReason))
            _newEventPopup.Open(_plugin.CreateNewEvent());
    }
}
