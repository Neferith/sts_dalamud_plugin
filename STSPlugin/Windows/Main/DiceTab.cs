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
    private const string NewEventPopup = "Nouvel event###sts_new_event";
    private const string WaitingReason = "En attente du /random.";
    private const float CardHeight = 222f;
    private const float DieSize = 56f;
    private const float LabelWidth = 76f;
    private const int ActionColumns = 2;

    // Même ordre que RollMode.
    private static readonly string[] ModeLabels = ["Normal", "Avantage", "Désavantage"];

    private readonly Plugin _plugin;
    private readonly Action _showCharacters;
    private bool _newEventRequested;
    private bool _newEventOpen;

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
        DrawFreeRoll();
        ImGui.Separator();
        DrawActions(active);
        ImGui.Spacing();
        DrawFooter();
    }

    /// <summary>Dessine la confirmation. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    internal void DrawPopups()
    {
        if (_newEventRequested)
        {
            _newEventRequested = false;
            _newEventOpen = true;
            ImGui.OpenPopup(NewEventPopup);
        }

        if (!_newEventOpen)
            return;

        ImGui.SetNextWindowPos(
            ImGui.GetWindowPos() + ImGui.GetWindowSize() / 2f,
            ImGuiCond.Appearing,
            new Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal(NewEventPopup, ref _newEventOpen, ImGuiWindowFlags.AlwaysAutoResize))
            return;

        try
        {
            DrawNewEventConfirmation();
        }
        finally
        {
            ImGui.EndPopup();
        }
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
        var style = ImGui.GetStyle();
        var start = ImGui.GetCursorPos();
        var right = start.X + ImGui.GetContentRegionAvail().X;
        var height = UiTheme.Scale(48f);
        var buttonX = right - Widgets.ButtonWidth(openLabel);

        Widgets.Portrait("active_portrait", _plugin.CharacterImages.GetPortrait(active), 48f);
        ImGui.SameLine(0f, UiTheme.Scale(12f));

        var textX = ImGui.GetCursorPosX();
        var textWidth = buttonX - style.ItemSpacing.X - textX;
        var lineHeight = ImGui.GetTextLineHeight();
        var gap = UiTheme.Scale(2f);
        var textY = start.Y + (height - 2f * lineHeight - gap) / 2f;
        var jobName = active.JobId is { } jobId ? _plugin.JobRepository.GetById(jobId)?.Name : null;

        ImGui.SetCursorPos(new Vector2(textX, textY));
        Widgets.SingleLineText(active.Name, UiColors.Text, textWidth);
        ImGui.SetCursorPos(new Vector2(textX, textY + lineHeight + gap));
        Widgets.SingleLineText(
            CharacterSummary.RankAndJob(Rank.Get(active.RankKey).Label, jobName),
            UiColors.LabelText,
            textWidth);

        ImGui.SetCursorPos(new Vector2(buttonX, start.Y + (height - UiTheme.Scale(32f)) / 2f));
        if (Widgets.Button(openLabel))
            _plugin.OpenCharacterWindow(active);

        ImGui.SetCursorPos(new Vector2(start.X, start.Y + height + style.ItemSpacing.Y));
    }

    private void DrawCard()
    {
        var card = DiceCardModel.Create(new DiceCardInput(
            Engine.State,
            Engine.LastResult,
            _plugin.RequestedActionName,
            _plugin.HasNoResponse,
            _plugin.IsRerollBlocked,
            Engine.EffectivePalier,
            Engine.RerollsLeft,
            Engine.RerollsTotal));

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.CardBackground);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, UiTheme.Scale(new Vector2(12f, 12f)));
        try
        {
            ImGui.BeginChild(
                "##dice_card",
                new Vector2(0f, UiTheme.Scale(CardHeight)),
                false,
                ImGuiWindowFlags.AlwaysUseWindowPadding
                    | ImGuiWindowFlags.NoScrollbar
                    | ImGuiWindowFlags.NoScrollWithMouse);
            try
            {
                DrawCardContent(card);
            }
            finally
            {
                ImGui.EndChild();
            }
        }
        finally
        {
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();
        }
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
            Widgets.Die(card.Dice[i].Text, card.Dice[i].Succeeded);
        }

        ImGui.SameLine(0f, UiTheme.Scale(20f));
        DrawBesideDice(card, diceTop, start.X + width - ImGui.GetCursorPosX());

        ImGui.SetCursorPos(new Vector2(start.X, diceTop + UiTheme.Scale(DieSize) + spacing.Y));
        DrawCardDetails(card, width);

        ImGui.SetCursorPos(new Vector2(start.X, ImGui.GetWindowHeight() - UiTheme.Scale(12f + 32f)));
        if (Widgets.Button(
                card.RerollLabel + "###reroll",
                ButtonKind.Primary,
                new Vector2(width, UiTheme.Scale(32f)),
                card.CanReroll,
                card.RerollDisabledReason))
            _plugin.StartReroll();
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
            if (card.RejectedLine is { } rejectedLine)
                Widgets.SingleLineText(rejectedLine, UiColors.MutedText, width);
        }
        finally
        {
            ImGui.PopStyleVar();
        }
    }

    private void DrawMode()
    {
        DrawRowLabel("Mode");
        var selected = (int)Engine.Mode;
        if (Widgets.SegmentedChoice("mode", ModeLabels, ref selected))
            Engine.Mode = (RollMode)selected;
    }

    private void DrawModifier()
    {
        DrawRowLabel("Modif MJ");
        var modifier = Engine.Modifier;
        if (Widgets.Counter("modifier", ref modifier, -3, 3, RollDisplay.Signed))
            Engine.Modifier = modifier;

        ImGui.SameLine();
        Widgets.RowText(
            RollDisplay.ModifierHint(modifier, Engine.CurrentRank.Palier, Engine.BasePalier),
            UiColors.MutedText);
    }

    private void DrawRowLabel(string label)
    {
        var x = ImGui.GetCursorPosX();
        Widgets.RowText(label, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(x + UiTheme.Scale(LabelWidth));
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
        var waiting = IsWaiting;
        var width = WidgetLayout.SegmentedButtonWidth(
            ImGui.GetContentRegionAvail().X,
            ActionColumns,
            ImGui.GetStyle().ItemSpacing.X);
        for (var i = 0; i < actions.Count; i++)
        {
            if (i % ActionColumns != 0)
                ImGui.SameLine();
            if (Widgets.ListButton("action_" + actions[i].Id, actions[i].Name, width, !waiting, WaitingReason))
                _plugin.StartRoll(actions[i]);
        }
    }

    private void DrawFreeRoll()
    {
        if (Widgets.Button(
                "Jet libre, sans action",
                ButtonKind.Primary,
                new Vector2(ImGui.GetContentRegionAvail().X, UiTheme.Scale(36f)),
                !IsWaiting,
                WaitingReason))
            _plugin.StartRoll(null);
    }

    private void DrawFooter()
    {
        const string newEventLabel = "Nouvel event…";
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        Widgets.RowText($"Rerolls : {Engine.RerollsLeft} sur {Engine.RerollsTotal}", UiColors.MutedText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - Widgets.ButtonWidth(newEventLabel));
        if (Widgets.Button(newEventLabel, enabled: !IsWaiting, disabledReason: WaitingReason))
            _newEventRequested = true;
    }

    private void DrawNewEventConfirmation()
    {
        const string cancelLabel = "Annuler";
        const string startLabel = "Commencer";
        var width = UiTheme.Scale(408f);
        var x = ImGui.GetCursorPosX();

        ImGui.TextUnformatted("Commencer un nouvel event ?");
        Widgets.WrappedText(
            $"Vos rerolls repassent à {Engine.RerollsTotal} et le jet affiché s'efface. L'historique reste.",
            UiColors.LabelText,
            width);
        ImGui.Spacing();

        var buttonsWidth = Widgets.ButtonWidth(cancelLabel)
            + ImGui.GetStyle().ItemSpacing.X
            + Widgets.ButtonWidth(startLabel);
        ImGui.SetCursorPosX(x + width - buttonsWidth);
        if (Widgets.Button(cancelLabel))
            CloseNewEvent();
        ImGui.SameLine();
        if (Widgets.Button(startLabel, ButtonKind.Primary, enabled: !IsWaiting, disabledReason: WaitingReason))
        {
            _plugin.ResetEvent();
            CloseNewEvent();
        }
    }

    private void CloseNewEvent()
    {
        _newEventOpen = false;
        ImGui.CloseCurrentPopup();
    }
}
