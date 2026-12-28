using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>En-tête de la fiche : portrait, identité, valeurs du rang et erreur d'enregistrement.</summary>
internal sealed class SheetHeader
{
    private const string CopyLabel = "Copier pour Discord";
    private const string EditLabel = "Modifier";
    private const string DoneLabel = "Terminer";
    private const string DismissLabel = "Fermer";
    private const float PortraitSize = 96f;

    private readonly Plugin _plugin;

    /// <summary>Crée l'en-tête.</summary>
    /// <param name="plugin">Plugin qui porte les règles et les portraits.</param>
    internal SheetHeader(Plugin plugin)
    {
        _plugin = plugin;
    }

    private Widgets Widgets => _plugin.Widgets;

    /// <summary>Dessine l'en-tête.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <param name="draft">Brouillon en cours, ou null en lecture.</param>
    /// <returns>Vrai si le joueur commence ou termine la modification.</returns>
    internal bool Draw(Character character, CharacterDraft? draft)
    {
        var start = ImGui.GetCursorPos();
        var right = start.X + ImGui.GetContentRegionAvail().X;
        Widgets.Portrait("portrait", _plugin.CharacterImages.GetPortrait(character), PortraitSize);

        var x = start.X + UiTheme.Scale(PortraitSize + 16f);
        ImGui.SetCursorPos(new Vector2(x, start.Y));
        var toggled = DrawIdentity(character, draft, x, right);
        DrawValues(character, x, right, start.Y + UiTheme.Scale(PortraitSize));

        ImGui.SetCursorPos(new Vector2(
            start.X, start.Y + UiTheme.Scale(PortraitSize) + ImGui.GetStyle().ItemSpacing.Y));
        DrawError(character);
        return toggled;
    }

    private bool DrawIdentity(Character character, CharacterDraft? draft, float x, float right)
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var y = ImGui.GetCursorPosY();
        var toggleLabel = draft is null ? EditLabel : DoneLabel;
        var toggleX = right - Widgets.ButtonWidth(toggleLabel);
        var copyX = toggleX - spacing - Widgets.ButtonWidth(CopyLabel);
        var textWidth = copyX - spacing - x;

        Widgets.SingleLineText(character.Name, UiColors.Text, textWidth);
        ImGui.SetCursorPos(new Vector2(x, y + ImGui.GetTextLineHeight() + UiTheme.Scale(4f)));
        var jobName = character.JobId is { } jobId ? _plugin.JobRepository.GetById(jobId)?.Name : null;
        Widgets.SingleLineText(
            CharacterSummary.WithJob(character.Race.Label(), jobName), UiColors.LabelText, textWidth);

        ImGui.SetCursorPos(new Vector2(copyX, y));
        if (Widgets.Button(CopyLabel, ButtonKind.Ghost))
            ImGui.SetClipboardText(DiscordSheetFormatter.Format(
                character, _plugin.JobRepository, _plugin.TraitRepository, _plugin.AbilityRepository, _plugin.ActionRepository));

        ImGui.SetCursorPos(new Vector2(toggleX, y));
        return Widgets.Button(
            toggleLabel,
            draft is null ? ButtonKind.Normal : ButtonKind.Primary,
            enabled: draft is not { IsModified: true },
            disabledReason: "Enregistrez ou annulez vos modifications dans l'Aperçu.");
    }

    private void DrawValues(Character character, float x, float right, float bottom)
    {
        var rank = Rank.Get(character.RankKey);
        var rerolls = RerollRules.Total(rank, CharacterTraits.Resolve(
            character, _plugin.TraitRepository, _plugin.ActionRepository.Catalog));
        var (reputation, tone) = SheetTexts.ReputationLevel(character.ReputationLevel);
        (string Label, string Value, Vector4 Color)[] values =
        [
            ("Rang", rank.Label, UiColors.Text),
            ("Palier", $"{rank.Palier}+", UiColors.Text),
            ("Rerolls", $"{rerolls}", UiColors.Text),
            ("Réputation", reputation, UiColors.For(tone)),
            ("Avoirs", $"{character.Credits}", UiColors.Text),
        ];

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var width = WidgetLayout.SegmentedButtonWidth(right - x, values.Length, spacing);
        var lineHeight = ImGui.GetTextLineHeight();
        var valueY = bottom - lineHeight;
        var labelY = valueY - UiTheme.Scale(4f) - lineHeight;
        for (var i = 0; i < values.Length; i++)
        {
            var columnX = x + i * (width + spacing);
            ImGui.SetCursorPos(new Vector2(columnX, labelY));
            Widgets.SingleLineText(values[i].Label, UiColors.LabelText, width);
            ImGui.SetCursorPos(new Vector2(columnX, valueY));
            Widgets.SingleLineText(values[i].Value, values[i].Color, width);
        }
    }

    private void DrawError(Character character)
    {
        var editor = _plugin.CharacterEditor;
        if (editor.Error is not { } error || editor.ErrorCharacterId != character.Id)
            return;

        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        var buttonX = right - Widgets.ButtonWidth(DismissLabel);
        var y = ImGui.GetCursorPosY();
        Widgets.AlignRow();
        Widgets.WrappedText(error, UiColors.Error, buttonX - ImGui.GetStyle().ItemSpacing.X - ImGui.GetCursorPosX());
        var bottom = ImGui.GetCursorPosY();
        ImGui.SetCursorPos(new Vector2(buttonX, y));
        if (Widgets.Button(DismissLabel, ButtonKind.Ghost))
            editor.ClearError();
        if (ImGui.GetCursorPosY() < bottom)
            ImGui.SetCursorPosY(bottom);
    }
}
