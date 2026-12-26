using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Main;

/// <summary>Onglet Personnages : source des fiches, liste et création.</summary>
internal sealed class CharactersTab
{
    private const string BusyReason = "Opération en cours.";
    private const string ActiveLabel = "Actif";
    private const string PlayLabel = "Jouer";
    private const string DeleteLabel = "Supprimer…";
    private const string CreateLabel = "Créer";
    private const int NameMaxLength = 64;

    private readonly Plugin _plugin;
    private readonly ConfirmPopup _deletePopup = new("Supprimer un personnage", "sts_delete_character");
    private string _newName = string.Empty;
    private Guid _deleteId;
    private string _deleteName = string.Empty;

    /// <summary>Crée l'onglet.</summary>
    /// <param name="plugin">Plugin qui porte les fiches et leurs opérations.</param>
    internal CharactersTab(Plugin plugin)
    {
        _plugin = plugin;
    }

    private Widgets Widgets => _plugin.Widgets;

    private CharacterRoster Roster => _plugin.CharacterRoster;

    /// <summary>Dessine l'onglet.</summary>
    internal void Draw()
    {
        DrawSource();
        DrawList();
        ImGui.Separator();
        DrawCreation();
    }

    /// <summary>Dessine la confirmation. À appeler en fin de fenêtre, hors de tout identifiant ImGui.</summary>
    internal void DrawPopups()
    {
        var confirmed = _deletePopup.Draw(Widgets, new ConfirmPopupContent(
            $"Supprimer la fiche de {_deleteName} ?",
            CharacterListTexts.DeleteWarning(_plugin.UsesSiteCharacters),
            "Supprimer la fiche",
            ButtonKind.Destructive,
            IsBusy: _plugin.IsCharacterOperationRunning,
            Error: Roster.DeleteError));
        if (confirmed)
            Roster.Delete(_deleteId, _deletePopup.Close);
    }

    private void DrawSource()
    {
        var fromSite = _plugin.UsesSiteCharacters;
        var reloadLabel = CharacterListTexts.ReloadLabel(fromSite);
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        var buttonX = right - Widgets.ButtonWidth(reloadLabel);

        if (fromSite)
            Widgets.StatusDot(UiColors.Success);
        Widgets.RowText(
            CharacterListTexts.Source(fromSite, _plugin.AuthState.Username),
            UiColors.Text,
            buttonX - ImGui.GetStyle().ItemSpacing.X - ImGui.GetCursorPosX());
        ImGui.SameLine();
        ImGui.SetCursorPosX(buttonX);
        if (Widgets.Button(
                reloadLabel,
                enabled: !_plugin.IsCharacterOperationRunning,
                disabledReason: BusyReason))
            Roster.Reload();

        DrawError(Roster.ReloadError);
    }

    private void DrawList()
    {
        var characters = _plugin.CharacterStore.All;
        if (characters.Count == 0)
        {
            Widgets.ColoredText("Aucun personnage. Créez-en un ci-dessous.", UiColors.MutedText);
            return;
        }

        var activeId = _plugin.CharacterStore.Active?.Id;
        foreach (var character in characters)
        {
            ImGui.PushID(character.Id.ToString());
            try
            {
                DrawCharacter(character, character.Id == activeId);
            }
            finally
            {
                ImGui.PopID();
            }
        }
    }

    private void DrawCharacter(Character character, bool isActive)
    {
        // Marges, en-tête, espace et boutons.
        var height = UiTheme.Scale(12f + CharacterHeader.Height + 8f + 32f + 12f);
        Widgets.Card("card", height, () =>
        {
            var rightWidth = isActive ? Widgets.StatusWidth(ActiveLabel) : Widgets.ButtonWidth(PlayLabel);
            CharacterHeader.Draw(_plugin, character, rightWidth, () =>
            {
                if (isActive)
                {
                    Widgets.StatusDot(UiColors.Success);
                    Widgets.RowText(ActiveLabel, UiColors.Success);
                }
                else if (Widgets.Button(PlayLabel, ButtonKind.Primary))
                {
                    _plugin.SetActiveCharacter.Execute(character);
                }
            });
            DrawCharacterActions(character, isActive);
        });
    }

    private void DrawCharacterActions(Character character, bool isActive)
    {
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        if (Widgets.Button("Ouvrir la fiche"))
            _plugin.OpenCharacterWindow(character);

        if (isActive)
        {
            ImGui.SameLine();
            if (Widgets.Button("Ne plus jouer", ButtonKind.Ghost))
                _plugin.SetActiveCharacter.Execute(null);
        }

        ImGui.SameLine();
        ImGui.SetCursorPosX(right - Widgets.ButtonWidth(DeleteLabel));
        if (Widgets.Button(
                DeleteLabel,
                ButtonKind.GhostDestructive,
                enabled: !_plugin.IsCharacterOperationRunning,
                disabledReason: BusyReason))
            AskDelete(character);
    }

    private void AskDelete(Character character)
    {
        _deleteId = character.Id;
        _deleteName = character.Name;
        Roster.ClearDeleteError();
        _deletePopup.Open();
    }

    private void DrawCreation()
    {
        Widgets.ColoredText("Nouveau personnage", UiColors.LabelText);

        var fieldWidth = ImGui.GetContentRegionAvail().X
            - ImGui.GetStyle().ItemSpacing.X
            - Widgets.ButtonWidth(CreateLabel);
        Widgets.TextField("new_name", ref _newName, "Nom du personnage", fieldWidth, NameMaxLength);
        ImGui.SameLine();

        var isBusy = _plugin.IsCharacterOperationRunning;
        if (Widgets.Button(
                CreateLabel,
                ButtonKind.Primary,
                enabled: !isBusy && !string.IsNullOrWhiteSpace(_newName),
                disabledReason: isBusy ? BusyReason : "Donnez un nom au personnage."))
            Roster.Create(_newName, () => _newName = string.Empty);

        DrawError(Roster.CreateError);
        Widgets.WrappedText(
            "Il est créé au rang Novice, puis se complète dans sa fiche.",
            UiColors.MutedText,
            ImGui.GetContentRegionAvail().X);
    }

    private void DrawError(string? error)
    {
        if (error is not null)
            Widgets.WrappedText(error, UiColors.Error, ImGui.GetContentRegionAvail().X);
    }
}
