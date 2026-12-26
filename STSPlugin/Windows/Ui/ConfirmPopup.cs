using System.Numerics;
using Dalamud.Bindings.ImGui;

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

/// <summary>Fenêtre modale de confirmation, ouverte et fermée depuis n'importe quel niveau d'identifiants.</summary>
internal sealed class ConfirmPopup
{
    private const string CancelLabel = "Annuler";
    private const float ContentWidth = 408f;

    private readonly string _name;
    private bool _openRequested;
    private bool _closeRequested;
    private bool _isOpen;

    /// <summary>Crée la fenêtre.</summary>
    /// <param name="title">Titre affiché.</param>
    /// <param name="id">Identifiant ImGui stable.</param>
    internal ConfirmPopup(string title, string id)
    {
        _name = $"{title}###{id}";
    }

    /// <summary>Demande l'ouverture au prochain dessin.</summary>
    internal void Open() => _openRequested = true;

    /// <summary>Demande la fermeture au prochain dessin.</summary>
    internal void Close() => _closeRequested = true;

    /// <summary>Dessine la fenêtre. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="content">Contenu de la demande.</param>
    /// <returns>Vrai si l'action vient d'être confirmée.</returns>
    internal bool Draw(Widgets widgets, ConfirmPopupContent content)
    {
        if (_openRequested)
        {
            _openRequested = false;
            _closeRequested = false;
            _isOpen = true;
            ImGui.OpenPopup(_name);
        }

        if (!_isOpen)
            return false;

        ImGui.SetNextWindowPos(
            ImGui.GetWindowPos() + ImGui.GetWindowSize() / 2f,
            ImGuiCond.Appearing,
            new Vector2(0.5f, 0.5f));

        // Sans croix pendant l'action : sinon un échec ne serait affiché nulle part.
        var visible = content.IsBusy
            ? ImGui.BeginPopupModal(_name, ImGuiWindowFlags.AlwaysAutoResize)
            : ImGui.BeginPopupModal(_name, ref _isOpen, ImGuiWindowFlags.AlwaysAutoResize);
        if (!visible)
            return false;

        try
        {
            if (_closeRequested)
            {
                CloseNow();
                return false;
            }

            return DrawContent(widgets, content);
        }
        finally
        {
            ImGui.EndPopup();
        }
    }

    private bool DrawContent(Widgets widgets, ConfirmPopupContent content)
    {
        var width = UiTheme.Scale(ContentWidth);
        var x = ImGui.GetCursorPosX();

        widgets.WrappedText(content.Question, UiColors.Text, width);
        widgets.WrappedText(content.Detail, UiColors.LabelText, width);
        if (content.Error is { } error)
            widgets.WrappedText(error, UiColors.Error, width);
        ImGui.Spacing();

        var buttonsWidth = Widgets.ButtonWidth(CancelLabel)
            + ImGui.GetStyle().ItemSpacing.X
            + Widgets.ButtonWidth(content.ConfirmLabel);
        ImGui.SetCursorPosX(x + width - buttonsWidth);
        if (widgets.Button(CancelLabel, enabled: !content.IsBusy))
            CloseNow();
        ImGui.SameLine();
        return widgets.Button(
            content.ConfirmLabel,
            content.ConfirmKind,
            enabled: content.CanConfirm && !content.IsBusy,
            disabledReason: content.DisabledReason);
    }

    private void CloseNow()
    {
        _closeRequested = false;
        _isOpen = false;
        ImGui.CloseCurrentPopup();
    }
}
