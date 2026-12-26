using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows;

/// <summary>Choix des actions affichées et création d'actions personnalisées.</summary>
public class ActionsWindow : StsWindow, IDisposable
{
    private const string BusyReason = "Opération en cours.";
    private const string CustomTag = "personnalisée";
    private const string DeleteLabel = "Supprimer";
    private const string CreateLabel = "Créer";
    private const string DoneLabel = "Terminer";
    private const float LabelWidth = 110f;
    private const float CheckboxHeight = 20f;
    private const float DeleteHeight = 24f;
    private const int NameMaxLength = 64;

    private readonly Plugin _plugin;
    private readonly HashSet<string> _newContexts = [];
    private string _newName = string.Empty;
    private IReadOnlyList<RollContextOption> _contextOptions = [];
    private (ActionRepository? Actions, TraitRepository? Traits) _contextSource;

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
        Size = new Vector2(480, 800);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    private Widgets Widgets => _plugin.Widgets;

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
        var customWidth = action.IsPredefined
            ? 0f
            : ImGui.CalcTextSize(CustomTag).X + Widgets.ButtonWidth(DeleteLabel) + 2f * spacing;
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
        Widgets.RowText(CustomTag, UiColors.MutedText, rowHeight: CheckboxHeight);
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

        DrawRowLabel("Nom");
        Widgets.TextField("name", ref _newName, "Nom de l'action", ImGui.GetContentRegionAvail().X, NameMaxLength);

        var options = GetContextOptions();
        DrawRowLabel("Compte pour");
        Widgets.Dropdown(
            "contexts",
            RollContexts.Summary(options, _newContexts),
            ImGui.GetContentRegionAvail().X,
            () => DrawContexts(options));

        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        Widgets.RowText("Les traits liés à ces jets s'appliquent.", UiColors.MutedText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - Widgets.ButtonWidth(CreateLabel));
        var isBusy = _plugin.IsCharacterOperationRunning;
        if (Widgets.Button(
                CreateLabel,
                enabled: !isBusy && !string.IsNullOrWhiteSpace(_newName),
                disabledReason: isBusy ? BusyReason : "Donnez un nom à l'action."))
            Create(active);
    }

    private IReadOnlyList<RollContextOption> GetContextOptions()
    {
        // Les repositories sont remplacés quand les règles sont rechargées.
        var source = (_plugin.ActionRepository, _plugin.TraitRepository);
        if (_contextSource != source)
        {
            _contextSource = source;
            _contextOptions = RollContexts.List(source.ActionRepository.GetAll(), source.TraitRepository.GetAll());
        }

        return _contextOptions;
    }

    private void DrawContexts(IReadOnlyList<RollContextOption> options)
    {
        foreach (var option in options)
        {
            var isSelected = _newContexts.Contains(option.Id);
            if (!Widgets.Checkbox(option.Id, option.Label, ref isSelected))
                continue;

            if (isSelected)
                _newContexts.Add(option.Id);
            else
                _newContexts.Remove(option.Id);
        }
    }

    private void DrawDone()
    {
        ImGui.SetCursorPosX(
            ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Widgets.ButtonWidth(DoneLabel));
        if (Widgets.Button(DoneLabel, ButtonKind.Primary))
            IsOpen = false;
    }

    private void DrawRowLabel(string label)
    {
        var x = ImGui.GetCursorPosX();
        Widgets.RowText(label, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(x + UiTheme.Scale(LabelWidth));
    }

    private void Create(Character active)
    {
        var create = _plugin.CreateCustomAction;
        var name = _newName;
        IReadOnlyList<string> contexts = [.. _newContexts];
        _plugin.CharacterEditor.TryRun(
            active.Id,
            async copy =>
            {
                await create.ExecuteAsync(copy, name, contexts);
                return null;
            },
            () =>
            {
                _newName = string.Empty;
                _newContexts.Clear();
            });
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
