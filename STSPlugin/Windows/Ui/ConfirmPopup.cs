namespace STSPlugin.Windows.Ui;

/// <summary>Contenu d'une demande de confirmation.</summary>
/// <param name="Question">Question posée.</param>
/// <param name="Detail">Conséquence de l'action.</param>
/// <param name="ConfirmLabel">Libellé du bouton de confirmation.</param>
/// <param name="ConfirmKind">Style du bouton de confirmation.</param>
/// <param name="CanConfirm">Indique si l'action est possible.</param>
/// <param name="DisabledReason">Raison affichée en infobulle si l'action est impossible.</param>
/// <param name="IsBusy">Indique que l'action est en cours : la fenêtre reste alors ouverte.</param>
/// <param name="Error">Échec de l'action, ou null.</param>
internal sealed record ConfirmPopupContent(
    string Question,
    string Detail,
    string ConfirmLabel,
    ButtonKind ConfirmKind,
    bool CanConfirm = true,
    string? DisabledReason = null,
    bool IsBusy = false,
    string? Error = null);

/// <summary>Demande de confirmation dans une fenêtre modale.</summary>
internal sealed class ConfirmPopup
{
    private readonly ModalPopup _modal;

    /// <summary>Crée la fenêtre.</summary>
    /// <param name="title">Titre affiché.</param>
    /// <param name="id">Identifiant ImGui stable.</param>
    internal ConfirmPopup(string title, string id)
    {
        _modal = new ModalPopup(title, id);
    }

    /// <inheritdoc cref="ModalPopup.Open"/>
    internal void Open() => _modal.Open();

    /// <inheritdoc cref="ModalPopup.Close"/>
    internal void Close() => _modal.Close();

    /// <summary>Dessine la fenêtre. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="content">Contenu de la demande.</param>
    /// <returns>Vrai si l'action vient d'être confirmée.</returns>
    internal bool Draw(Widgets widgets, ConfirmPopupContent content)
        => _modal.Draw(content.IsBusy, () =>
        {
            var width = UiTheme.Scale(ModalPopup.ContentWidth);
            widgets.WrappedText(content.Question, UiColors.Text, width);
            widgets.WrappedText(content.Detail, UiColors.LabelText, width);
            if (content.Error is { } error)
                widgets.WrappedText(error, UiColors.Error, width);

            return _modal.DrawButtons(
                widgets,
                content.ConfirmLabel,
                content.ConfirmKind,
                content.IsBusy,
                content.CanConfirm,
                content.DisabledReason);
        });
}
