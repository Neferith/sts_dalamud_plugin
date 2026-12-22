using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Resources;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre principale du plugin : enregistrement, scènes interrompues et bibliothèque.
/// Sections simples (pas de BeginTabBar). Aucune I/O dans Draw() : la bibliothèque est
/// chargée en arrière-plan avec un numéro de version (un résultat périmé est jeté) et
/// une erreur s'affiche sans nouvel essai à chaque image. Les erreurs s'affichent ici,
/// jamais dans le chat. Les boutons sont désactivés pendant une opération.
/// </summary>
public sealed class MainWindow : Window
{
    private static readonly Vector4 ColError = new(0.64f, 0.17f, 0.17f, 1f);

    private readonly Plugin _plugin;

    private string _startTitle = string.Empty;
    private string _startPlace = string.Empty;
    private bool _placeTouched;
    private bool _includeRecent;

    private string _searchQuery = string.Empty;
    private LibraryDatePreset _datePreset = LibraryDatePreset.All;
    private int _libraryVersion;
    private bool _libraryLoading;
    private IReadOnlyList<Scene> _scenes = [];
    private IReadOnlyList<UnreadableScene> _unreadable = [];
    private IReadOnlyList<Scene> _interrupted = [];
    private string? _libraryError;

    // Cache du résultat filtré : recalculé seulement si la liste, la recherche,
    // le preset ou le jour courant change.
    private IReadOnlyList<Scene> _filtered = [];
    private IReadOnlyList<Scene>? _filterSource;
    private string? _filterQuery;
    private LibraryDatePreset _filterPreset;
    private DateTime _filterDay;

    private Guid? _renamingId;
    private string _renameTitle = string.Empty;
    private string _renamePlace = string.Empty;

    private Guid? _deleteConfirmId;
    private bool _deleteModalOpen;

    private MainTab _activeTab = MainTab.Scenes;
    private bool _reminderVisible;
    private int _bufferDraft;

    private enum MainTab { Scenes, Settings }

    /// <summary>Initialise une nouvelle instance de la fenêtre principale.</summary>
    /// <param name="plugin">Plugin propriétaire, pour lire l'état et exécuter les actions.</param>
    public MainWindow(Plugin plugin)
        : base(Strings.MainWindowTitle)
    {
        _plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 300),
            MaximumSize = new Vector2(900, 700),
        };
        Size = new Vector2(620, 520);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <inheritdoc/>
    public override void OnOpen()
    {
        base.OnOpen();
        RefreshStartPlace();
        RequestLoad();
    }

    /// <summary>Recharge la bibliothèque (commandes start/stop, si la fenêtre est ouverte).</summary>
    public void ReloadLibrary() => RequestLoad();

    /// <summary>Changement de zone : préremplit le lieu si le joueur n'a pas saisi le sien.</summary>
    public void OnTerritoryChanged() => RefreshStartPlace();

    private void RefreshStartPlace()
    {
        if (!_placeTouched)
            _startPlace = _plugin.GetCurrentPlace();
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        var busy = _plugin.OperationInProgress;

        // Erreurs en haut de la fenêtre, avant les sections — jamais dans le chat.
        if (!string.IsNullOrEmpty(_plugin.LastCommandError))
            ImGui.TextColored(ColError, _plugin.LastCommandError);
        if (!string.IsNullOrEmpty(_plugin.WriteQueue.LastError))
            ImGui.TextColored(ColError, _plugin.WriteQueue.LastError);
        if (!string.IsNullOrEmpty(_plugin.StartupWarning))
            ImGui.TextColored(ColError, _plugin.StartupWarning);
        if (!string.IsNullOrEmpty(_libraryError))
            ImGui.TextColored(ColError, _libraryError);

        DrawReminder();

        // Onglets gérés à la main (pas de BeginTabBar).
        if (ImGui.Button(Strings.TabScenes))
            _activeTab = MainTab.Scenes;
        ImGui.SameLine();
        if (ImGui.Button(Strings.TabSettings))
            _activeTab = MainTab.Settings;
        ImGui.Separator();

        if (_activeTab == MainTab.Scenes)
        {
            DrawRecordingSection(busy);
            ImGui.Separator();
            DrawInterruptedSection(busy);
            ImGui.Separator();
            DrawLibrarySection(busy);
        }
        else
        {
            DrawSettingsSection();
        }

        DrawDeleteModal(busy);
    }

    // ---------------------------------------------------------------- Enregistrement

    private void DrawRecordingSection(bool busy)
    {
        var recorder = _plugin.Recorder;
        var state = recorder.State;
        var scene = recorder.CurrentScene;

        ImGui.Text(Strings.SectionRecording);

        if (state == RecorderState.Idle)
        {
            ImGui.InputText(Strings.TitleLabel, ref _startTitle, 100);
            if (ImGui.InputText(Strings.PlaceLabel, ref _startPlace, 100))
                _placeTouched = true;

            // « ### » : identifiant ImGui fixe, le compteur change le texte affiché.
            var includeLabel = string.Format(
                Strings.IncludeRecentLabel,
                _plugin.Configuration.GetClampedBufferMinutes(),
                recorder.BufferedCount) + "###include_recent";
            ImGui.Checkbox(includeLabel, ref _includeRecent);

            DisabledButton(Strings.StartButton, busy, () =>
            {
                var title = _startTitle;
                var place = _startPlace;
                var include = _includeRecent;
                _plugin.RunUiAction(
                    () => _plugin.StartScene.ExecuteAsync(title, place, include, _plugin.Configuration.Cleaning),
                    () =>
                    {
                        // Vider le titre seulement après un démarrage réussi ; le lieu est
                        // re-prérempli (sinon une 2e scène au même endroit partirait sans lieu).
                        _startTitle = string.Empty;
                        _placeTouched = false;
                        RefreshStartPlace();
                        _plugin.NotifySceneStarted();
                    });
            });
            return;
        }

        var stateLabel = state == RecorderState.Recording ? Strings.StateRecording : Strings.StatePaused;
        ImGui.Text($"{stateLabel} — {scene?.Title}");
        ImGui.Text($"{Strings.EntriesLabel} : {scene?.EntryCount ?? 0}");

        if (state == RecorderState.Recording)
            DisabledButton(Strings.PauseButton, busy, () => _plugin.RunUiAction(() => _plugin.PauseScene.ExecuteAsync()));
        else
            DisabledButton(Strings.ResumeButton, busy, () => _plugin.RunUiAction(() => _plugin.ResumeScene.ExecuteAsync()));

        ImGui.SameLine();
        DisabledButton(Strings.StopButton, busy, () => _plugin.RunUiAction(() => _plugin.StopScene.ExecuteAsync(), RequestLoad));
    }

    // ---------------------------------------------------------------- Scènes interrompues

    private void DrawInterruptedSection(bool busy)
    {
        ImGui.Text(Strings.SectionInterrupted);

        if (_interrupted.Count == 0)
        {
            ImGui.Text(Strings.NoInterruptedLabel);
            return;
        }

        foreach (var scene in _interrupted)
        {
            ImGui.PushID($"int-{scene.Id}");
            ImGui.Text($"{scene.Title} — {scene.Place}");
            ImGui.SameLine();
            // Reprendre refusé si une scène est déjà active (le use case refuserait aussi).
            DisabledButton(Strings.ResumeButton, busy || _plugin.Recorder.ActiveSceneId is not null,
                () => _plugin.RunUiAction(() => _plugin.ResumeInterruptedScene.ExecuteAsync(scene.Id), RequestLoad));
            ImGui.SameLine();
            DisabledButton(Strings.FinishButton, busy,
                () => _plugin.RunUiAction(() => _plugin.FinishInterruptedScene.ExecuteAsync(scene.Id), RequestLoad));
            ImGui.PopID();
        }
    }

    // ---------------------------------------------------------------- Bibliothèque

    private void DrawLibrarySection(bool busy)
    {
        ImGui.Text(Strings.SectionLibrary);

        ImGui.InputText(Strings.SearchLabel, ref _searchQuery, 100);

        if (ImGui.BeginCombo(Strings.DateFilterLabel, PresetLabel(_datePreset)))
        {
            foreach (var preset in Enum.GetValues<LibraryDatePreset>())
            {
                var selected = _datePreset == preset;
                if (ImGui.Selectable(PresetLabel(preset), selected))
                    _datePreset = preset;
                if (selected)
                    ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }

        ImGui.SameLine();
        if (ImGui.Button(Strings.RefreshButton))
            RequestLoad();

        if (_libraryLoading)
            ImGui.Text(Strings.LoadingLabel);

        var activeId = _plugin.Recorder.ActiveSceneId;
        var pendingIds = PendingSceneIds();
        var visible = VisibleScenes();

        // Zone défilante : les commandes restent visibles au-dessus de la liste.
        if (ImGui.BeginChild("##library_list", new Vector2(0, 280), true))
        {
            foreach (var scene in visible)
                DrawSceneRow(scene, busy, activeId, pendingIds);

            if (visible.Count == 0 && !_libraryLoading)
                ImGui.Text(Strings.NoScenesLabel);
        }
        ImGui.EndChild();

        if (_unreadable.Count > 0)
        {
            ImGui.Text(Strings.UnreadableHeader);
            foreach (var unreadable in _unreadable)
                ImGui.Text($"{unreadable.SceneId} : {unreadable.Error}");
        }
    }

    private void DrawSceneRow(Scene scene, bool busy, Guid? activeId, HashSet<Guid> pendingIds)
    {
        ImGui.PushID($"scene-{scene.Id}");

        var local = TimeZoneInfo.ConvertTime(scene.StartedAt, TimeZoneInfo.Local);
        ImGui.Text($"{local:dd/MM/yyyy HH:mm} — {scene.Title} — {scene.Place} — {scene.EntryCount} {Strings.LinesLabel}");

        // Renommer/supprimer refusés sur la scène active ou avec des entrées en attente.
        var blocked = busy || activeId == scene.Id || pendingIds.Contains(scene.Id);
        ImGui.SameLine();
        DisabledButton(Strings.RenameButton, blocked, () =>
        {
            _renamingId = scene.Id;
            _renameTitle = scene.Title;
            _renamePlace = scene.Place;
        });
        ImGui.SameLine();
        DisabledButton(Strings.DeleteButton, blocked, () =>
        {
            _deleteConfirmId = scene.Id;
            _deleteModalOpen = true;
        });

        if (_renamingId == scene.Id)
        {
            ImGui.InputText(Strings.TitleLabel, ref _renameTitle, 100);
            ImGui.InputText(Strings.PlaceLabel, ref _renamePlace, 100);
            DisabledButton(Strings.ValidateButton, busy, () =>
            {
                var id = scene.Id;
                var title = _renameTitle;
                var place = _renamePlace;
                _renamingId = null;
                _plugin.RunUiAction(() => _plugin.RenameScene.ExecuteAsync(id, title, place), RequestLoad);
            });
            ImGui.SameLine();
            if (ImGui.Button(Strings.CancelButton))
                _renamingId = null;
        }

        ImGui.PopID();
    }

    private void DrawDeleteModal(bool busy)
    {
        if (_deleteConfirmId is not { } deleteId)
            return;

        ImGui.OpenPopup(Strings.DeleteConfirmTitle);
        if (ImGui.BeginPopupModal(Strings.DeleteConfirmTitle, ref _deleteModalOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            var title = _scenes.FirstOrDefault(s => s.Id == deleteId)?.Title ?? deleteId.ToString();
            ImGui.TextWrapped(string.Format(Strings.DeleteConfirmText, title));

            DisabledButton(Strings.ConfirmButton, busy, () =>
            {
                _deleteModalOpen = false;
                _deleteConfirmId = null;
                ImGui.CloseCurrentPopup();
                _plugin.RunUiAction(() => _plugin.DeleteScene.ExecuteAsync(deleteId), RequestLoad);
            });
            ImGui.SameLine();
            if (ImGui.Button(Strings.CancelButton))
            {
                _deleteModalOpen = false;
                _deleteConfirmId = null;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
        else if (!_deleteModalOpen)
        {
            // Fermée sans choix (clic à côté) : on oublie la demande.
            _deleteConfirmId = null;
        }
    }

    // ---------------------------------------------------------------- Chargement arrière-plan

    /// <summary>
    /// Demande un rechargement en arrière-plan. Le numéro de version est incrémenté :
    /// à la complétion, un résultat périmé (version différente) est jeté. Une erreur
    /// est mémorisée pour affichage, sans nouvel essai automatique.
    /// </summary>
    private void RequestLoad()
    {
        var version = ++_libraryVersion;
        _libraryLoading = true;
        _libraryError = null;

        _ = Task.Run(async () =>
        {
            try
            {
                var library = await _plugin.LoadLibraryAsync();
                var interrupted = await _plugin.ListInterruptedScenes.ExecuteAsync();
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    if (version != _libraryVersion)
                        return; // Résultat périmé : jeté.

                    _scenes = library.Scenes;
                    _unreadable = library.Unreadable;
                    _interrupted = interrupted;
                    _libraryLoading = false;
                });
            }
            catch (Exception ex)
            {
                _ = Plugin.Framework.RunOnTick(() =>
                {
                    if (version != _libraryVersion)
                        return;

                    _libraryError = ex.Message;
                    _libraryLoading = false;
                });
            }
        });
    }

    private HashSet<Guid> PendingSceneIds()
    {
        var ids = new HashSet<Guid>();
        foreach (var pending in _plugin.Recorder.PeekPending())
            ids.Add(pending.SceneId);
        return ids;
    }

    /// <summary>
    /// Résultat filtré mis en cache : recalculé seulement si la liste, la recherche,
    /// le preset ou le jour courant change.
    /// </summary>
    private IReadOnlyList<Scene> VisibleScenes()
    {
        var today = TimeZoneInfo.ConvertTime(TimeProvider.System.GetUtcNow(), TimeZoneInfo.Local).Date;
        if (!ReferenceEquals(_filterSource, _scenes)
            || _filterQuery != _searchQuery
            || _filterPreset != _datePreset
            || _filterDay != today)
        {
            _filtered = SceneLibraryFilter.Apply(_scenes, _searchQuery, _datePreset, TimeProvider.System, TimeZoneInfo.Local);
            _filterSource = _scenes;
            _filterQuery = _searchQuery;
            _filterPreset = _datePreset;
            _filterDay = today;
        }

        return _filtered;
    }

    private static string PresetLabel(LibraryDatePreset preset) => preset switch
    {
        LibraryDatePreset.All => Strings.PresetAll,
        LibraryDatePreset.Last7Days => Strings.Preset7Days,
        LibraryDatePreset.Last30Days => Strings.Preset30Days,
        _ => preset.ToString(),
    };

    /// <summary>Affiche le rappel de première scène (ouvre la fenêtre). Ne bloque pas le démarrage.</summary>
    public void ShowReminder()
    {
        _reminderVisible = true;
        IsOpen = true;
    }

    private void DrawReminder()
    {
        if (!_reminderVisible)
            return;

        ImGui.TextWrapped(Strings.ReminderIntroLabel);
        ImGui.TextWrapped(Strings.ReminderText);
        if (ImGui.Button(Strings.ReminderCopyButton))
            ImGui.SetClipboardText(Strings.ReminderText);
        ImGui.SameLine();
        if (ImGui.Button(Strings.ReminderCloseButton))
        {
            // Noté comme vu quand le joueur le ferme, pas quand il s'affiche.
            _reminderVisible = false;
            _plugin.Configuration.ReminderSeen = true;
            _plugin.Configuration.Save();
        }
        ImGui.Separator();
    }

    private void DrawSettingsSection()
    {
        var config = _plugin.Configuration;

        ImGui.Text(Strings.SettingsChannelsHeader);
        foreach (var channel in Enum.GetValues<SceneChannel>())
        {
            var enabled = config.GetEnabledChannels().Contains(channel);
            if (ImGui.Checkbox(Strings.ChannelLabel(channel), ref enabled))
            {
                // Nouvelle liste créée puis remplacement de la propriété : jamais de
                // modification en place (la capture lit GetEnabledChannels() à chaque message).
                config.EnabledChannels = config.WithChannel(channel, enabled);
                config.Save();
            }
        }

        if (config.GetEnabledChannels().Contains(SceneChannel.TellIncoming)
            || config.GetEnabledChannels().Contains(SceneChannel.TellOutgoing))
            ImGui.TextWrapped(Strings.TellsWarning);

        ImGui.Separator();
        ImGui.SliderInt(Strings.BufferMinutesLabel, ref _bufferDraft, 0, 60);
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            // Appliqué quand le joueur a fini de régler, pas à chaque valeur intermédiaire.
            // Ctrl+clic permet de saisir une valeur hors limites : on borne avant d'appliquer.
            _plugin.SetBufferMinutes(Math.Clamp(_bufferDraft, 0, 60));
        }
        else if (!ImGui.IsItemActive())
        {
            _bufferDraft = config.GetClampedBufferMinutes();
        }
        ImGui.TextWrapped(Strings.BufferHintLabel);

        ImGui.Separator();
        ImGui.Text(Strings.CleaningHeader);
        var keepRolls = config.Cleaning.KeepRolls;
        if (ImGui.Checkbox(Strings.KeepRollsLabel, ref keepRolls))
        {
            config.Cleaning.KeepRolls = keepRolls;
            config.Save();
        }
        var simpleParentheses = config.Cleaning.CleanSimpleParentheses;
        if (ImGui.Checkbox(Strings.CleanSimpleParenthesesLabel, ref simpleParentheses))
        {
            config.Cleaning.CleanSimpleParentheses = simpleParentheses;
            config.Save();
        }
    }

    /// <summary>Bouton éventuellement désactivé (opération en cours, scène active, entrées en attente).</summary>
    private static void DisabledButton(string label, bool disabled, Action onClick)
    {
        if (disabled)
            ImGui.BeginDisabled();
        var clicked = ImGui.Button(label);
        if (disabled)
            ImGui.EndDisabled();
        if (clicked && !disabled)
            onClick();
    }
}
