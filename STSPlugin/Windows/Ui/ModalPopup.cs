using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace STSPlugin.Windows.Ui;

/// <summary>Fenêtre modale, ouverte et fermée depuis n'importe quel niveau d'identifiants.</summary>
internal sealed class ModalPopup
{
    /// <summary>Largeur habituelle du contenu, avant mise à l'échelle.</summary>
    internal const float ContentWidth = 408f;

    private const string CancelLabel = "Annuler";

    private readonly string _id;
    private readonly float _width;
    private string _name;
    private bool _openRequested;
    private bool _closeRequested;
    private bool _isOpen;

    /// <summary>Crée la fenêtre.</summary>
    /// <param name="title">Titre affiché.</param>
    /// <param name="id">Identifiant ImGui stable.</param>
    /// <param name="width">Largeur du contenu, avant mise à l'échelle.</param>
    internal ModalPopup(string title, string id, float width = ContentWidth)
    {
        _id = id;
        _width = width;
        _name = Name(title);
    }

    /// <summary>Demande l'ouverture au prochain dessin.</summary>
    internal void Open() => _openRequested = true;

    /// <summary>Demande l'ouverture au prochain dessin, sous un autre titre.</summary>
    /// <param name="title">Titre affiché.</param>
    internal void Open(string title)
    {
        _name = Name(title);
        Open();
    }

    /// <summary>Demande la fermeture au prochain dessin.</summary>
    internal void Close() => _closeRequested = true;

    /// <summary>Dessine la fenêtre. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    /// <param name="isBusy">Indique que l'action est en cours : la fenêtre reste alors ouverte.</param>
    /// <param name="drawContent">Dessin du contenu, qui rend vrai si l'action est confirmée.</param>
    /// <returns>Vrai si l'action vient d'être confirmée.</returns>
    internal bool Draw(bool isBusy, Func<bool> drawContent)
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
        var visible = isBusy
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

            return drawContent();
        }
        finally
        {
            ImGui.EndPopup();
        }
    }

    /// <summary>Dessine « Annuler » et le bouton de confirmation, alignés à droite du contenu.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="confirmLabel">Libellé du bouton de confirmation.</param>
    /// <param name="confirmKind">Style du bouton de confirmation.</param>
    /// <param name="isBusy">Indique que l'action est en cours.</param>
    /// <param name="canConfirm">Indique si l'action est possible.</param>
    /// <param name="disabledReason">Raison affichée en infobulle si l'action est impossible.</param>
    /// <returns>Vrai si l'action vient d'être confirmée.</returns>
    internal bool DrawButtons(
        Widgets widgets,
        string confirmLabel,
        ButtonKind confirmKind,
        bool isBusy,
        bool canConfirm = true,
        string? disabledReason = null)
    {
        ImGui.Spacing();
        var buttonsWidth = Widgets.ButtonWidth(CancelLabel)
            + ImGui.GetStyle().ItemSpacing.X
            + Widgets.ButtonWidth(confirmLabel);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + UiTheme.Scale(_width) - buttonsWidth);
        if (widgets.Button(CancelLabel, enabled: !isBusy))
            CloseNow();
        ImGui.SameLine();
        return widgets.Button(
            confirmLabel,
            confirmKind,
            enabled: canConfirm && !isBusy,
            disabledReason: disabledReason);
    }

    /// <summary>Le titre peut changer : ImGui ne retient que ce qui suit les dièses.</summary>
    private string Name(string title) => $"{title}###{_id}";

    private void CloseNow()
    {
        _closeRequested = false;
        _isOpen = false;
        ImGui.CloseCurrentPopup();
    }
}
