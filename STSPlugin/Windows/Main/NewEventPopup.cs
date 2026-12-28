using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Main;

/// <summary>Fenêtre qui commence un event : choix du milieu, puis confirmation.</summary>
internal sealed class NewEventPopup
{
    private const float LabelWidth = 96f;

    private readonly ModalPopup _modal = new("Nouvel event", "sts_new_event");
    private NewEventDraft? _draft;

    /// <summary>Ouvre la fenêtre au prochain dessin.</summary>
    /// <param name="draft">Event à préparer.</param>
    internal void Open(NewEventDraft draft)
    {
        _draft = draft;
        _modal.Open();
    }

    /// <summary>Dessine la fenêtre. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="canStart">Indique si l'event peut commencer.</param>
    /// <param name="disabledReason">Raison affichée en infobulle sinon.</param>
    /// <returns>L'event à commencer, ou null.</returns>
    internal NewEventDraft? Draw(Widgets widgets, bool canStart, string disabledReason)
    {
        if (_draft is not { } draft)
            return null;

        var confirmed = _modal.Draw(isBusy: false, () =>
        {
            DrawContent(widgets, draft);
            return _modal.DrawButtons(
                widgets, "Commencer", ButtonKind.Primary, isBusy: false, canStart, disabledReason);
        });
        if (!confirmed)
            return null;

        _modal.Close();
        return draft;
    }

    private static void DrawContent(Widgets widgets, NewEventDraft draft)
    {
        var width = UiTheme.Scale(ModalPopup.ContentWidth);
        widgets.WrappedText("Commencer un nouvel event ?", UiColors.Text, width);
        foreach (var choice in draft.Choices)
        {
            widgets.RowLabel(choice.Name, LabelWidth);
            var selected = choice.SelectedId;
            if (widgets.Select(
                    choice.CharacteristicId,
                    choice.SelectedLabel,
                    width - UiTheme.Scale(LabelWidth),
                    choice.Options,
                    ref selected))
                draft.Select(choice.CharacteristicId, selected);
        }

        widgets.WrappedText(draft.Detail, UiColors.LabelText, width);
    }
}
