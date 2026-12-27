using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows;

/// <summary>Choix des actions affichées et création d'actions personnalisées.</summary>
public class ActionsWindow : StsWindow, IDisposable
{
    private const string BusyReason = "Opération en cours.";
    private const string DeleteLabel = "Supprimer";
    private const string CreateLabel = "Créer";
    private const string DoneLabel = "Terminer";
    private const float LabelWidth = 120f;
    private const float DescriptionShare = 0.4f;
    private const float CheckboxHeight = 20f;
    private const float DeleteHeight = 24f;
    private const int NameMaxLength = 64;

    private readonly Plugin _plugin;
    private readonly CustomActionDraft _draft = new();

    /// <summary>Crée la fenêtre.</summary>
    /// <param name="plugin">Plugin qui porte les actions et leurs enregistrements.</param>
    public ActionsWindow(Plugin plugin)
        : base("STS — Mes actions##sts_actions")
    {
        _plugin = plugin;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(380, 420),
            MaximumSize = new Vector2(800, 1400),
        };
        Size = new Vector2(480, 880);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    private Widgets Widgets => _plugin.Widgets;

    private ActionCatalog Catalog => _plugin.ActionRepository.Catalog;

    /// <inheritdoc/>
    public void Dispose() { }

    /// <inheritdoc/>
    protected override void DrawContent()
    {
        if (_plugin.GetActiveCharacter.Execute() is not { } active)
        {
            Widgets.ColoredText("Aucun personnage actif.", UiColors.MutedText);
            return;
        }

        Widgets.WrappedText(
            "Les actions cochées apparaissent dans l'onglet Dés et dans la barre de raccourcis.",
            UiColors.LabelText,
            ImGui.GetContentRegionAvail().X);
        if (_plugin.CharacterEditor.ErrorCharacterId == active.Id && _plugin.CharacterEditor.Error is { } error)
            Widgets.WrappedText(error, UiColors.Error, ImGui.GetContentRegionAvail().X);

        DrawActions(active);
        ImGui.Separator();
        DrawCreation(active);
        ImGui.Separator();
        DrawDone();
    }

    private void DrawActions(Character active)
    {
        var actions = _plugin.GetActionsForCharacter.GetAll(active);
        var allIds = actions.Select(action => action.Id).ToList();
        foreach (var action in actions)
        {
            ImGui.PushID(action.Id);
            try
            {
                DrawAction(active, action, allIds);
            }
            finally
            {
                ImGui.PopID();
            }
        }
    }

    private void DrawAction(Character active, RollAction action, IReadOnlyList<string> allIds)
    {
        var draft = _plugin.QuickbarDraft;
        var selected = draft.Get(active);
        var isSelected = QuickbarSelection.IsSelected(selected, allIds, action.Id);
        var isLast = !QuickbarSelection.CanToggle(selected, allIds, action.Id);
        var canEdit = draft.CanEdit(active) && !_plugin.CharacterRoster.IsBusy;

        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        var description = action.IsPredefined ? string.Empty : CustomActionDraft.Describe(action, Catalog);
        var deleteWidth = Widgets.ButtonWidth(DeleteLabel) + 2f * spacing;
        // La place que le nom laisse libre, et au moins sa part de la ligne.
        var nameWidth = UiTheme.Scale(CheckboxHeight) + spacing + ImGui.CalcTextSize(action.Name).X;
        var available = ImGui.GetContentRegionAvail().X;
        var descriptionWidth = Math.Min(
            ImGui.CalcTextSize(description).X,
            Math.Max(available * DescriptionShare, available - deleteWidth - nameWidth));
        var customWidth = action.IsPredefined ? 0f : descriptionWidth + deleteWidth;
        if (Widgets.Checkbox(
                "selected",
                action.Name,
                ref isSelected,
                ImGui.GetContentRegionAvail().X - customWidth,
                canEdit && !isLast,
                isLast ? "Gardez au moins une action." : BusyReason))
            draft.Toggle(active, allIds, action.Id);

        if (action.IsPredefined)
            return;

        ImGui.SameLine();
        Widgets.RowText(description, UiColors.MutedText, descriptionWidth, CheckboxHeight);
        ImGui.SameLine();
        ImGui.SetCursorPos(new Vector2(
            right - Widgets.ButtonWidth(DeleteLabel),
            ImGui.GetCursorPosY() - UiTheme.Scale((DeleteHeight - CheckboxHeight) / 2f)));
        if (Widgets.Button(
                DeleteLabel,
                ButtonKind.GhostDestructive,
                new Vector2(Widgets.ButtonWidth(DeleteLabel), UiTheme.Scale(DeleteHeight)),
                !_plugin.IsCharacterOperationRunning,
                BusyReason))
            Delete(active, action.Id);
    }

    private void DrawCreation(Character active)
    {
        Widgets.ColoredText("Nouvelle action personnalisée", UiColors.LabelText);

        Widgets.RowLabel("Nom", LabelWidth);
        var name = _draft.Name;
        if (Widgets.TextField("name", ref name, "Nom de l'action", ImGui.GetContentRegionAvail().X, NameMaxLength))
            _draft.Name = name;

        DrawType();
        foreach (var field in _draft.Fields(Catalog))
            DrawField(field);

        DrawHelpAndCreate(active);
    }

    private void DrawType()
    {
        Widgets.RowLabel("Type d'action", LabelWidth);
        var typeId = _draft.SelectedType(Catalog)?.Id;
        if (Widgets.Select(
                "type",
                _draft.TypeName(Catalog),
                ImGui.GetContentRegionAvail().X,
                Catalog.Types.Select(type => ((string?)type.Id, type.Name)),
                ref typeId)
            && typeId is not null)
            _draft.SelectType(typeId);
    }

    private void DrawField(CustomActionField field)
    {
        Widgets.RowLabel(field.Name, LabelWidth);
        var value = field.Selected;
        if (Widgets.Select(
                "field_" + field.CharacteristicId,
                field.Preview,
                ImGui.GetContentRegionAvail().X,
                field.Options,
                ref value))
            _draft.SelectValue(field.CharacteristicId, value);
    }

    private void DrawHelpAndCreate(Character active)
    {
        var start = ImGui.GetCursorPos();
        var available = ImGui.GetContentRegionAvail().X;
        var buttonWidth = Widgets.ButtonWidth(CreateLabel);
        var help = _draft.Help(Catalog, _plugin.EquippedTraits);
        if (_draft.NeedsWeapon(Catalog))
            help += "\nDemande une arme maîtrisée.";

        ImGui.SetCursorPos(start + new Vector2(available - buttonWidth, 0f));
        var isBusy = _plugin.IsCharacterOperationRunning;
        var obstacle = isBusy ? BusyReason : _draft.Obstacle(Catalog);
        if (Widgets.Button(CreateLabel, enabled: obstacle is null, disabledReason: obstacle))
            Create(active);

        var afterButton = ImGui.GetCursorPosY();
        ImGui.SetCursorPos(start + new Vector2(0f, UiTheme.Scale(6f)));
        Widgets.WrappedText(help, UiColors.MutedText, available - buttonWidth - ImGui.GetStyle().ItemSpacing.X);
        ImGui.SetCursorPosY(Math.Max(afterButton, ImGui.GetCursorPosY()));
    }

    private void DrawDone()
    {
        ImGui.SetCursorPosX(
            ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Widgets.ButtonWidth(DoneLabel));
        if (Widgets.Button(DoneLabel, ButtonKind.Primary))
            IsOpen = false;
    }

    private void Create(Character active)
    {
        if (_draft.CreateDetails(Catalog) is not { } details)
            return;

        var create = _plugin.CreateCustomAction;
        var name = _draft.Name;
        _plugin.CharacterEditor.TryRun(
            active.Id,
            async copy =>
            {
                await create.ExecuteAsync(copy, name, details);
                return null;
            },
            _draft.Clear);
    }

    private void Delete(Character active, string actionId)
    {
        var delete = _plugin.DeleteCustomAction;
        _plugin.CharacterEditor.TryRun(active.Id, async copy =>
        {
            await delete.ExecuteAsync(copy, actionId);
            return null;
        });
    }
}
