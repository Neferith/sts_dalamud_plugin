using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Players;
using SceneLog.Resources;
using SceneLog.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre principale du plugin (refonte lot 8.1) : onglets gérés à la main
/// [Enregistrement] [Bibliothèque] [Réglages], bandeau de la scène en cours sur les
/// trois onglets, contenu de l'onglet. Présentation uniquement : aucun use case,
/// stockage ou capture modifié ; toutes les fonctions actuelles restent accessibles.
/// Aucune I/O dans Draw() : la bibliothèque est chargée en arrière-plan avec un
/// numéro de version (un résultat périmé est jeté) et une erreur s'affiche sans
/// nouvel essai à chaque image. Les erreurs s'affichent ici, jamais dans le chat.
/// Couleurs communes dans <see cref="UiColors"/>, tailles dans Draw() multipliées par
/// ImGuiHelpers.GlobalScale (Size et SizeConstraints sont déjà mis à l'échelle par
/// Window), icônes FontAwesome via ImGuiComponents.IconButton, pas de BeginTabBar ni
/// d'emoji.
/// Les popups s'ouvrent au même niveau d'identifiants que leur BeginPopup : depuis
/// un menu, un drapeau est posé puis la popup ouverte après EndPopup.
/// </summary>
public sealed class MainWindow : Window
{
    private const string RenamePopupId = "##rename_scene_popup";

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

    // Renommage en popup (lot 8.1) : drapeau posé depuis le menu, popup ouverte
    // après EndPopup, au même niveau que BeginPopupModal.
    private Scene? _renameRequested;
    private Guid? _renamingId;
    private bool _renameOpen;
    private string _renameTitle = string.Empty;
    private string _renamePlace = string.Empty;

    private Scene? _deleteRequested;
    private Guid? _deleteConfirmId;
    private bool _deleteModalOpen;

    private MainTab _activeTab = MainTab.Recording;
    private bool _reminderVisible;
    private int _bufferDraft;

    // Choix des participants fait AVANT le démarrage (lot 5.3) : vidé après un
    // démarrage réussi, la scène suivante repart sur « Tout le monde ».
    private ParticipantMode _pendingMode = ParticipantMode.Everyone;
    private readonly List<Speaker> _pendingParticipants = [];
    private IReadOnlyList<PlayerCandidate> _partyCandidates = [];
    private bool _partyShown;
    private IReadOnlyList<PlayerCandidate> _nearbyCandidates = [];
    private bool _nearbyShown;
    private string _candidateQuery = string.Empty;

    private enum MainTab { Recording, Library, Settings }

    /// <summary>Contexte de la section participants : avant le démarrage ou pendant la scène.</summary>
    private enum ParticipantContext { BeforeStart, DuringScene }

    /// <summary>Initialise une nouvelle instance de la fenêtre principale.</summary>
    /// <param name="plugin">Plugin propriétaire, pour lire l'état et exécuter les actions.</param>
    /// <remarks>
    /// Pas de facteur ImGuiHelpers.GlobalScale ici : Window l'applique DÉJÀ à Size et
    /// SizeConstraints (WindowHost.cs). Le facteur ne sert que pour les tailles dans Draw().
    /// </remarks>
    public MainWindow(Plugin plugin)
        : base(Strings.MainWindowTitle)
    {
        _plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(560, 420),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(760, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        // Fond presque opaque : on ne lit plus les autres fenêtres à travers.
        BgAlpha = 0.97f;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Marges de fenêtre 16 x 12 (à l'échelle) : poussées AVANT Draw (dans Draw,
    /// ce serait trop tard pour la fenêtre elle-même), retirées dans PostDraw.
    /// </remarks>
    public override void PreDraw()
    {
        base.PreDraw();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 12) * ImGuiHelpers.GlobalScale);
    }

    /// <inheritdoc/>
    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        base.PostDraw();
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
        // Thème commun (lot 8) : poussé autour de tout le contenu, retiré quoi qu'il arrive.
        UiTheme.Push();
        try
        {
            DrawContent();
        }
        finally
        {
            UiTheme.Pop();
        }
    }

    private void DrawContent()
    {
        var busy = _plugin.OperationInProgress;

        // Erreurs en haut de la fenêtre, avant les sections — jamais dans le chat.
        if (!string.IsNullOrEmpty(_plugin.LastCommandError))
            ImGui.TextColored(UiColors.Error, _plugin.LastCommandError);
        if (!string.IsNullOrEmpty(_plugin.WriteQueue.LastError))
            ImGui.TextColored(UiColors.Error, _plugin.WriteQueue.LastError);
        if (!string.IsNullOrEmpty(_plugin.StartupWarning))
            ImGui.TextColored(UiColors.Error, _plugin.StartupWarning);
        if (!string.IsNullOrEmpty(_libraryError))
            ImGui.TextColored(UiColors.Error, _libraryError);

        DrawReminder();
        DrawTabs();
        DrawBanner(busy);

        switch (_activeTab)
        {
            case MainTab.Recording:
                DrawRecordingTab(busy);
                break;
            case MainTab.Library:
                DrawLibraryTab(busy);
                break;
            case MainTab.Settings:
                DrawSettingsSection();
                break;
        }

        DrawRenamePopup(busy);
        DrawDeleteModal(busy);
    }

    // ---------------------------------------------------------------- Onglets

    private void DrawTabs()
    {
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var rowStart = ImGui.GetCursorScreenPos();
        var rowWidth = ImGui.GetContentRegionAvail().X;

        // 4 px entre deux onglets, pas de SameLine après le dernier.
        DrawTab(Strings.TabRecording, MainTab.Recording);
        ImGui.SameLine(0f, 4f * s);
        DrawTab(Strings.TabLibrary, MainTab.Library);
        ImGui.SameLine(0f, 4f * s);
        DrawTab(Strings.TabSettings, MainTab.Settings);

        // Séparateur juste dessous, sans espace : tracé au draw list à la base des
        // onglets, puis le curseur remonte de l'ItemSpacing (plus 1 px pour ne pas
        // recouvrir le trait).
        var bottom = ImGui.GetItemRectMax().Y;
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(rowStart.X, bottom),
            new Vector2(rowStart.X + rowWidth, bottom),
            ImGui.GetColorU32(ImGuiCol.Separator),
            1f * s);
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() - style.ItemSpacing.Y + 1f * s);
    }

    /// <summary>
    /// Onglet en TEXTE souligné, plus en bouton : fond transparent, #2A2A2E au survol,
    /// hauteur 36, 14 px de marge de chaque côté du texte. Actif : texte blanc, trait
    /// #D1494F de 3 px en bas sur toute la largeur. Inactif : texte #B9B9C2.
    /// </summary>
    private void DrawTab(string label, MainTab tab)
    {
        var s = ImGuiHelpers.GlobalScale;
        var active = _activeTab == tab;
        var size = new Vector2(ImGui.CalcTextSize(label).X + 28f * s, 36f * s);

        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.TabHoveredBackground);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.TabHoveredBackground);
        ImGui.PushStyleColor(ImGuiCol.Text, active ? UiColors.TabActiveText : UiColors.LabelText);
        if (ImGui.Button(label, size))
            SelectTab(tab);
        ImGui.PopStyleColor(4);

        if (active)
        {
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            ImGui.GetWindowDrawList().AddRectFilled(
                new Vector2(min.X, max.Y - 3f * s),
                max,
                ImGui.GetColorU32(UiColors.TabUnderline));
        }
    }

    private void SelectTab(MainTab tab)
    {
        _activeTab = tab;
        // Ouvrir Bibliothèque recharge la liste.
        if (tab == MainTab.Library)
            RequestLoad();
    }

    // ---------------------------------------------------------------- Bandeau (lot 8.1)

    /// <summary>
    /// Bandeau de la scène en cours, sur les TROIS onglets : une vraie boîte
    /// (BeginChild, ChildBg #2B1416, marges 12 x 8, hauteur = frame + 16). Dedans,
    /// sur UNE ligne : point centré verticalement sur la hauteur d'un bouton, durée
    /// et titre (même calcul que le DTR via <see cref="SceneLogFormat.Elapsed"/>),
    /// puis les boutons collés à droite via <see cref="UiTheme.AlignRight"/>. « Arrêter »
    /// porte les couleurs du bouton principal.
    /// </summary>
    private void DrawBanner(bool busy)
    {
        var recorder = _plugin.Recorder;
        var scene = recorder.CurrentScene;
        if (recorder.ActiveSceneId is not { } activeId || scene is null || scene.Id != activeId)
            return;

        var state = recorder.State;
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var elapsed = SceneLogFormat.Elapsed(scene, TimeProvider.System);

        // Un SEUL « Pause » ou « Reprendre » dans la mesure, selon l'état.
        var pauseLabel = state == RecorderState.Recording ? Strings.PauseButton : Strings.ResumeButton;
        var buttonsWidth = MeasureButtonsWidth(Strings.ReadButton, Strings.ExportButton, pauseLabel, Strings.StopButton);

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.BannerBackground);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * s);
        if (ImGui.BeginChild("##banner", new Vector2(0, ImGui.GetFrameHeight() + 16f * s), false,
                ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar))
        {
            var dotWidth = 2f * BannerDotRadius(s) + style.ItemSpacing.X;
            var text = MainWindowModel.FitText(
                MainWindowModel.BannerText(state, scene, elapsed),
                ImGui.GetContentRegionAvail().X - buttonsWidth - dotWidth - 2f * style.ItemSpacing.X,
                t => ImGui.CalcTextSize(t).X);

            var dotColor = state == RecorderState.Paused ? UiColors.PausedDot : UiColors.RecordingDot;
            DrawDot(dotColor, s);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(text);

            UiTheme.AlignRight(buttonsWidth);
            if (ImGui.Button(Strings.ReadButton))
                _plugin.OpenSceneReader(scene.Id, scene.Title);
            ImGui.SameLine();
            if (ImGui.Button(Strings.ExportButton))
                _plugin.OpenSceneExport(scene.Id, scene.Title);
            ImGui.SameLine();
            if (state == RecorderState.Recording)
                DisabledButton(Strings.PauseButton, busy, () => _plugin.RunUiAction(() => _plugin.PauseScene.ExecuteAsync()));
            else
                DisabledButton(Strings.ResumeButton, busy, () => _plugin.RunUiAction(() => _plugin.ResumeScene.ExecuteAsync()));
            ImGui.SameLine();
            // « Arrêter » aux couleurs du bouton principal.
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
            DisabledButton(Strings.StopButton, busy, () => _plugin.RunUiAction(() => _plugin.StopScene.ExecuteAsync(), RequestLoad));
            ImGui.PopStyleColor(3);
        }
        ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
    }

    /// <summary>Rayon du point du bandeau et du tableau (mis à l'échelle).</summary>
    private static float BannerDotRadius(float scale) => 4f * scale;

    /// <summary>
    /// Point coloré dessiné au draw list (AddCircleFilled), centré verticalement sur
    /// la hauteur d'un bouton : pas de glyphe FontAwesome rendu avec la police du texte.
    /// Avance le curseur de la largeur du point.
    /// </summary>
    private static void DrawDot(Vector4 color, float scale)
    {
        var radius = BannerDotRadius(scale);
        var pos = ImGui.GetCursorScreenPos();
        var frameHeight = ImGui.GetFrameHeight();
        var center = new Vector2(pos.X + radius, pos.Y + frameHeight / 2f);
        ImGui.GetWindowDrawList().AddCircleFilled(center, radius, ImGui.GetColorU32(color));
        ImGui.Dummy(new Vector2(radius * 2f, frameHeight));
    }

    /// <summary>
    /// Largeur exacte de boutons côte à côte : CalcTextSize de chaque
    /// libellé + FramePadding du style (×2) + ItemSpacing entre les boutons.
    /// Aucune valeur estimée.
    /// </summary>
    private static float MeasureButtonsWidth(params string[] labels)
    {
        var style = ImGui.GetStyle();
        var width = 0f;
        for (var i = 0; i < labels.Length; i++)
        {
            if (i > 0)
                width += style.ItemSpacing.X;
            width += ImGui.CalcTextSize(labels[i]).X + 2f * style.FramePadding.X;
        }
        return width;
    }

    /// <summary>Espace vertical entre les blocs (14 px, à l'échelle).</summary>
    private static void VSpace(float scale)
        => ImGui.Dummy(new Vector2(0, 14f * scale));

    // ---------------------------------------------------------------- Onglet Enregistrement

    private void DrawRecordingTab(bool busy)
    {
        var recorder = _plugin.Recorder;
        var scene = recorder.CurrentScene;
        var active = recorder.ActiveSceneId is { } activeId && scene?.Id == activeId;

        if (active)
        {
            // Avec une scène en cours : la section des participants seule (le bandeau
            // au-dessus porte l'état et les commandes).
            if (scene is not null)
            {
                DrawParticipantsSection(
                    scene.ParticipantMode,
                    scene.SelectedParticipants,
                    setMode: m => ApplySelection(m, scene.SelectedParticipants),
                    add: s =>
                    {
                        var list = scene.SelectedParticipants.ToList();
                        if (!list.Any(p => p.Matches(s)))
                            list.Add(s);
                        ApplySelection(ParticipantMode.Selected, list);
                    },
                    remove: s => ApplySelection(
                        scene.ParticipantMode,
                        scene.SelectedParticipants.Where(p => !p.Matches(s)).ToList()),
                    busy,
                    ParticipantContext.DuringScene);
            }
            return;
        }

        var scale = ImGuiHelpers.GlobalScale;
        DrawInterruptedAmber(busy);
        if (_interrupted.Count > 0)
            VSpace(scale);
        DrawStartForm(busy);

        // « Dernière scène » ancrée en BAS de la fenêtre, avec son séparateur, si la
        // place le permet ; si la fenêtre est trop petite, elle suit le contenu.
        var last = MainWindowModel.LastFinishedScene(_scenes);
        if (last is not null)
        {
            var style = ImGui.GetStyle();
            var blockHeight = ImGui.GetTextLineHeightWithSpacing()
                + ImGui.GetFrameHeightWithSpacing()
                + style.ItemSpacing.Y;
            var availY = ImGui.GetContentRegionAvail().Y;
            if (availY > blockHeight + 14f * scale)
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + availY - blockHeight);
            DrawLastScene(last);
        }
    }

    /// <summary>
    /// Scènes interrompues : mêmes boîtes que le bandeau (BeginChild, marges 12 x 8,
    /// hauteur = frame + 16), fond #3A2C10, texte #FFDF9B, libellé
    /// « Scène interrompue : « Titre », N lignes ». Pas de titre de section au-dessus.
    /// </summary>
    private void DrawInterruptedAmber(bool busy)
    {
        if (_interrupted.Count == 0)
            return;

        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var activeId = _plugin.Recorder.ActiveSceneId;
        var boxHeight = ImGui.GetFrameHeight() + 16f * s;

        foreach (var scene in _interrupted)
        {
            ImGui.PushID($"int-{scene.Id}");
            ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.InterruptedBackground);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * s);
            if (ImGui.BeginChild("##int_row", new Vector2(0, boxHeight), false,
                    ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar))
            {
                var buttonsWidth = MeasureButtonsWidth(Strings.ResumeButton, Strings.FinishButton);
                var text = string.Format(
                    Strings.InterruptedRowLabel,
                    scene.Title,
                    MainWindowModel.CountLabel(scene.EntryCount, Strings.LineSingular, Strings.LinePlural));
                ImGui.PushStyleColor(ImGuiCol.Text, UiColors.InterruptedText);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(MainWindowModel.FitText(
                    text,
                    ImGui.GetContentRegionAvail().X - buttonsWidth - 2f * style.ItemSpacing.X,
                    t => ImGui.CalcTextSize(t).X));
                ImGui.PopStyleColor();

                UiTheme.AlignRight(buttonsWidth);
                // Reprendre refusé si une scène est déjà active (le use case refuserait aussi).
                DisabledButton(Strings.ResumeButton, busy || activeId is not null,
                    () => _plugin.RunUiAction(() => _plugin.ResumeInterruptedScene.ExecuteAsync(scene.Id), RequestLoad));
                ImGui.SameLine();
                DisabledButton(Strings.FinishButton, busy,
                    () => _plugin.RunUiAction(() => _plugin.FinishInterruptedScene.ExecuteAsync(scene.Id), RequestLoad));
            }
            ImGui.EndChild();
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();
            ImGui.PopID();
        }
    }

    private void DrawStartForm(bool busy)
    {
        var recorder = _plugin.Recorder;
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        // Titre 60 % de la largeur, Lieu 40 %, libellés #B9B9C2 au-dessus des champs.
        // Le libellé « Lieu » est aligné sur le X exact de son champ (même calcul que
        // la ligne des champs : titleWidth + ItemSpacing du style).
        var avail = ImGui.GetContentRegionAvail().X - style.ItemSpacing.X;
        var titleWidth = avail * 0.6f;
        var placeWidth = avail * 0.4f;
        var rowStartX = ImGui.GetCursorPosX();
        ImGui.TextColored(UiColors.LabelText, Strings.TitleLabel);
        ImGui.SameLine(rowStartX + titleWidth + style.ItemSpacing.X);
        ImGui.TextColored(UiColors.LabelText, Strings.PlaceLabel);
        ImGui.SetNextItemWidth(titleWidth);
        ImGui.InputText("##start_title", ref _startTitle, 100);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(placeWidth);
        if (ImGui.InputText("##start_place", ref _startPlace, 100))
            _placeTouched = true;

        // Case du tampon : masquée si le tampon est vide ; dans ce cas, démarrer
        // sans le reprendre. PAS de Dummy quand elle est masquée : un seul espace
        // de 14 px sépare alors Titre/Lieu des participants.
        var buffered = recorder.BufferedCount;
        if (buffered > 0)
        {
            VSpace(s);
            // « ### » : identifiant ImGui fixe, le compteur change le texte affiché.
            var label = string.Format(
                Strings.IncludeRecentLabel,
                _plugin.Configuration.GetClampedBufferMinutes(),
                MainWindowModel.CountLabel(buffered, Strings.MessageSingular, Strings.MessagePlural)) + "###include_recent";
            ImGui.Checkbox(label, ref _includeRecent);
        }
        else
        {
            _includeRecent = false;
        }

        VSpace(s);

        // Choix des participants avant le démarrage (section inchangée, lot 8.2).
        DrawParticipantsSection(
            _pendingMode,
            _pendingParticipants,
            setMode: m => _pendingMode = m,
            add: s2 =>
            {
                if (!_pendingParticipants.Any(p => p.Matches(s2)))
                    _pendingParticipants.Add(s2);
            },
            remove: s2 => _pendingParticipants.RemoveAll(p => p.Matches(s2)),
            busy,
            ParticipantContext.BeforeStart);

        VSpace(s);

        // Bouton principal : rouge foncé, pleine largeur, 44 px de haut (à l'échelle),
        // un seul par écran.
        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
        DisabledButton(Strings.StartRecordingButton, busy, StartScene, new Vector2(ImGui.GetContentRegionAvail().X, 44f * s));
        ImGui.PopStyleColor(3);
    }

    private void StartScene()
    {
        var title = _startTitle;
        var place = _startPlace;
        var include = _includeRecent;
        var mode = _pendingMode;
        var participants = _pendingParticipants.ToList();
        var gamePlace = _plugin.GamePlace;
        _plugin.RunUiAction(
            () => _plugin.StartScene.ExecuteAsync(title, place, include, _plugin.Configuration.Cleaning, mode, participants, gamePlace),
            () =>
            {
                // Vider le titre seulement après un démarrage réussi ; le lieu est
                // re-prérempli (sinon une 2e scène au même endroit partirait sans lieu).
                _startTitle = string.Empty;
                _placeTouched = false;
                RefreshStartPlace();
                // Sélection d'avant-démarrage vidée : la scène suivante repart
                // sur « Tout le monde ».
                _pendingMode = ParticipantMode.Everyone;
                _pendingParticipants.Clear();
                _partyShown = false;
                _nearbyShown = false;
                _partyCandidates = [];
                _nearbyCandidates = [];
                _plugin.NotifySceneStarted();
            });
    }

    /// <summary>« Dernière scène » : séparateur, libellé #B9B9C2, titre et compteur, boutons collés à droite.</summary>
    private void DrawLastScene(Scene last)
    {
        var style = ImGui.GetStyle();
        ImGui.Separator();
        ImGui.TextColored(UiColors.LabelText, Strings.LastSceneHeader);

        var buttonsWidth = MeasureButtonsWidth(Strings.ReadButton, Strings.ExportButton);
        var text = $"{last.Title} — {MainWindowModel.CountLabel(last.EntryCount, Strings.LineSingular, Strings.LinePlural)}";
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(MainWindowModel.FitText(
            text,
            ImGui.GetContentRegionAvail().X - buttonsWidth - 2f * style.ItemSpacing.X,
            t => ImGui.CalcTextSize(t).X));

        UiTheme.AlignRight(buttonsWidth);
        if (ImGui.Button(Strings.ReadButton))
            _plugin.OpenSceneReader(last.Id, last.Title);
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportButton))
            _plugin.OpenSceneExport(last.Id, last.Title);
    }

    /// <summary>Applique un changement de participants à la scène active (use case).
    /// Le joueur local est transmis pour le préremplissage Everyone → Selected.</summary>
    private void ApplySelection(ParticipantMode mode, IReadOnlyList<Speaker> participants)
        => _plugin.RunUiAction(() => _plugin.UpdateSceneSelection.ExecuteAsync(mode, participants, _plugin.GetLocalPlayerSpeaker()));

    // ---------------------------------------------------------------- Participants (lot 5.3, inchangé)

    /// <summary>
    /// Section « Participants enregistrés » : combo de mode, liste des choisis (le joueur
    /// local n'en est pas retirable), ajout depuis l'équipe, les personnages autour, les
    /// personnes ayant parlé récemment (avant démarrage) ou hors sélection (pendant la
    /// scène). Les listes de candidats sont lues sur le fil du jeu AU CLIC SEULEMENT
    /// (bouton d'ouverture, Actualiser), pas à chaque image.
    /// </summary>
    private void DrawParticipantsSection(
        ParticipantMode mode,
        IReadOnlyList<Speaker> participants,
        Action<ParticipantMode> setMode,
        Action<Speaker> add,
        Action<Speaker> remove,
        bool busy,
        ParticipantContext context)
    {
        ImGui.Text(Strings.ParticipantsHeader);

        var modeLabel = mode == ParticipantMode.Everyone ? Strings.ModeEveryoneLabel : Strings.ModeSelectedLabel;
        if (ImGui.BeginCombo(Strings.ParticipantsComboLabel, modeLabel))
        {
            if (ImGui.Selectable(Strings.ModeEveryoneLabel, mode == ParticipantMode.Everyone))
                setMode(ParticipantMode.Everyone);
            if (ImGui.Selectable(Strings.ModeSelectedLabel, mode == ParticipantMode.Selected))
                setMode(ParticipantMode.Selected);
            ImGui.EndCombo();
        }

        if (mode != ParticipantMode.Selected)
            return;

        // Démarrer en Selected avec une liste vide est permis : seul le joueur local
        // est enregistré, et la fenêtre le signale.
        if (participants.Count == 0)
            ImGui.TextWrapped(Strings.OnlyLocalHint);

        var local = _plugin.GetLocalPlayerSpeaker();

        // COPIE : avant le démarrage, remove modifie _pendingParticipants pendant
        // l'énumération (« Collection was modified » dans Draw()).
        foreach (var participant in participants.ToList())
        {
            ImGui.PushID($"part-{participant.Key}");
            var isLocal = participant.Matches(local);
            ImGui.Text(isLocal ? $"{participant.Key} {Strings.LocalPlayerTag}" : participant.Key);
            if (!isLocal)
            {
                ImGui.SameLine();
                DisabledButton(Strings.RemoveButton, busy, () => remove(participant));
            }
            ImGui.PopID();
        }

        DrawCandidateSources(participants, add, busy);

        if (context == ParticipantContext.DuringScene)
            DrawOutOfSelection(add, busy);
        else
            DrawRecentBufferSpeakers(participants, add, busy);
    }

    /// <summary>Sources d'ajout : équipe et personnages autour, lus au clic seulement.</summary>
    private void DrawCandidateSources(IReadOnlyList<Speaker> chosen, Action<Speaker> add, bool busy)
    {
        var local = _plugin.GetLocalPlayerSpeaker();

        if (ImGui.Button(Strings.PartyCandidatesButton))
        {
            // Lecture sur le fil du jeu, au clic seulement.
            _partyCandidates = _plugin.GetPartyMembers();
            _partyShown = !_partyShown;
            if (!_partyShown)
                _partyCandidates = [];
        }

        ImGui.SameLine();
        if (ImGui.Button(Strings.NearbyCandidatesButton))
        {
            _nearbyShown = !_nearbyShown;
            _nearbyCandidates = _nearbyShown ? _plugin.GetNearbyPlayers() : [];
        }

        if (_partyShown || _nearbyShown)
        {
            ImGui.InputText(Strings.SearchLabel, ref _candidateQuery, 100);

            if (_nearbyShown && ImGui.Button(Strings.RefreshButton))
                _nearbyCandidates = _plugin.GetNearbyPlayers();
        }

        if (_partyShown)
            DrawCandidateList(
                "party",
                PlayerCatalog.FilterParty(_partyCandidates, local, chosen, _candidateQuery),
                add, busy);

        if (_nearbyShown)
            DrawCandidateList(
                "nearby",
                PlayerCatalog.FilterNearby(_nearbyCandidates, local, chosen, _candidateQuery),
                add, busy);
    }

    private void DrawCandidateList(string id, IReadOnlyList<PlayerCandidate> candidates, Action<Speaker> add, bool busy)
    {
        // Hauteur fixe : la liste défile sans pousser les commandes hors de la fenêtre.
        if (ImGui.BeginChild($"##cand_{id}", new Vector2(0, 150), true))
        {
            if (candidates.Count == 0)
            {
                ImGui.Text(Strings.NoCandidateLabel);
            }
            else
            {
                foreach (var candidate in candidates)
                {
                    ImGui.PushID($"cand-{candidate.Name}-{candidate.World}");
                    var label = candidate.World is null ? candidate.Name : $"{candidate.Name}@{candidate.World}";
                    if (candidate.Distance is not null)
                        label += $" ({candidate.Distance.Value:0} m)";
                    ImGui.Text(label);
                    ImGui.SameLine();
                    DisabledButton(Strings.AddButton, busy, () => add(new Speaker(candidate.Name, candidate.World)));
                    ImGui.PopID();
                }
            }
        }
        ImGui.EndChild();
    }

    /// <summary>
    /// Source « Ont parlé récemment » (avant le démarrage) : noms distincts du tampon,
    /// du plus récent au plus ancien. Le recorder exclut le joueur local ; la sélection
    /// d'avant-démarrage vivant dans la fenêtre, les personnes déjà choisies sont
    /// filtrées ici.
    /// </summary>
    private void DrawRecentBufferSpeakers(IReadOnlyList<Speaker> chosen, Action<Speaker> add, bool busy)
    {
        var recent = _plugin.Recorder.RecentBufferSpeakers
            .Where(s => !chosen.Any(p => p.Matches(s)))
            .ToList();
        if (recent.Count == 0)
            return;

        ImGui.Text(Strings.RecentSpeakersHeader);
        // Zone défilante à hauteur fixe, comme les autres listes.
        if (ImGui.BeginChild("##recent_list", new Vector2(0, 150), true))
        {
            foreach (var speaker in recent)
            {
                ImGui.PushID($"recent-{speaker.Key}");
                ImGui.Text(speaker.Key);
                ImGui.SameLine();
                DisabledButton(Strings.AddButton, busy, () => add(speaker));
                ImGui.PopID();
            }
        }
        ImGui.EndChild();
    }

    /// <summary>Personnes ayant parlé hors sélection : noms en mémoire seulement.</summary>
    private void DrawOutOfSelection(Action<Speaker> add, bool busy)
    {
        var outOfSelection = _plugin.Recorder.OutOfSelectionSpeakers;
        if (outOfSelection.Count == 0)
            return;

        ImGui.Text(Strings.OutOfSelectionHeader);
        ImGui.TextWrapped(Strings.OutOfSelectionHint);
        // Zone défilante à hauteur fixe, comme les autres listes.
        if (ImGui.BeginChild("##oos_list", new Vector2(0, 150), true))
        {
            foreach (var speaker in outOfSelection)
            {
                ImGui.PushID($"oos-{speaker.Key}");
                ImGui.Text(speaker.Key);
                ImGui.SameLine();
                DisabledButton(Strings.AddButton, busy, () => add(speaker));
                ImGui.PopID();
            }
        }
        ImGui.EndChild();
    }

    // ---------------------------------------------------------------- Onglet Bibliothèque (lot 8.1)

    private void DrawLibraryTab(bool busy)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        // Barre de recherche sur une ligne, rien ne dépasse : champ avec aide qui
        // prend la largeur RESTANTE, puis dates (170 px, sans libellé à droite),
        // puis l'icône Actualiser (IconButton, police d'icônes dédiée).
        var refreshSize = ImGui.GetFrameHeight();
        var comboWidth = 170f * scale;
        var searchWidth = ImGui.GetContentRegionAvail().X
            - comboWidth - refreshSize - 2f * style.ItemSpacing.X;
        ImGui.SetNextItemWidth(searchWidth);
        ImGui.InputTextWithHint("##library_search", Strings.SearchHint, ref _searchQuery, 100);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(comboWidth);
        if (ImGui.BeginCombo("##date_filter", PresetLabel(_datePreset)))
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
        if (ImGuiComponents.IconButton("##refresh_library", FontAwesomeIcon.SyncAlt, new Vector2(refreshSize)))
            RequestLoad();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Strings.RefreshButton);

        if (_libraryLoading)
            ImGui.TextUnformatted(Strings.LoadingLabel);

        var activeId = _plugin.Recorder.ActiveSceneId;
        var pendingIds = PendingSceneIds();
        var visible = VisibleScenes();

        // Dossiers illisibles : leur hauteur est RÉSERVÉE sous le tableau (en-tête +
        // quatre lignes au plus, puis défilement) pour que le tableau ne prenne pas
        // toute la place.
        var lineHeight = ImGui.GetTextLineHeightWithSpacing();
        var unreadableRows = Math.Min(_unreadable.Count, 4);
        var reservedHeight = _unreadable.Count > 0
            ? lineHeight + unreadableRows * lineHeight + style.ItemSpacing.Y
            : 0f;
        var avail = ImGui.GetContentRegionAvail();

        // Table : en-tête fixe (ScrollY), défilement, hauteur restante moins la
        // zone réservée, colonnes redimensionnables. BordersInnerH (lignes), pas de
        // BordersInnerV. Colonne Actions à la largeur EXACTE des boutons (lire,
        // exporter, icône « … » carrée = hauteur de frame, + padding des cellules),
        // le reste au titre et au lieu.
        var actionsWidth = MeasureButtonsWidth(Strings.ReadButton, Strings.ExportButton)
            + 2f * style.ItemSpacing.X
            + ImGui.GetFrameHeight()
            + 2f * style.CellPadding.X;
        var tableFlags = ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY
            | ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH;
        if (ImGui.BeginTable("##library_table", 5, tableFlags, new Vector2(avail.X, avail.Y - reservedHeight)))
        {
            ImGui.TableSetupColumn(Strings.ColDate, ImGuiTableColumnFlags.WidthFixed, 110f * scale, 0);
            ImGui.TableSetupColumn(Strings.ColTitle, ImGuiTableColumnFlags.WidthStretch, 1f, 0);
            ImGui.TableSetupColumn(Strings.ColPlace, ImGuiTableColumnFlags.WidthStretch, 1f, 0);
            ImGui.TableSetupColumn(Strings.ColLines, ImGuiTableColumnFlags.WidthFixed, 70f * scale, 0);
            ImGui.TableSetupColumn(Strings.ColActions, ImGuiTableColumnFlags.WidthFixed, actionsWidth, 0);
            ImGui.TableHeadersRow();

            if (visible.Count == 0 && !_libraryLoading)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextDisabled(Strings.NoScenesLabel);
            }

            foreach (var scene in visible)
                DrawSceneRowTable(scene, busy, activeId, pendingIds, scale);

            ImGui.EndTable();
        }

        // Drapeaux posés depuis les menus : ouvrir les popups ICI, après EndPopup et
        // la table, au même niveau d'identifiants que leur BeginPopupModal.
        if (_renameRequested is { } renameReq)
        {
            _renameRequested = null;
            _renamingId = renameReq.Id;
            _renameTitle = renameReq.Title;
            _renamePlace = renameReq.Place;
            _renameOpen = true;
            ImGui.OpenPopup(RenamePopupId);
        }
        if (_deleteRequested is { } deleteReq)
        {
            _deleteRequested = null;
            _deleteConfirmId = deleteReq.Id;
            _deleteModalOpen = true;
            ImGui.OpenPopup(Strings.DeleteConfirmTitle);
        }

        // Les dossiers illisibles restent signalés sous le tableau, dans la hauteur
        // réservée : quatre lignes visibles au plus, puis défilement.
        if (_unreadable.Count > 0)
        {
            ImGui.TextUnformatted(Strings.UnreadableHeader);
            if (ImGui.BeginChild("##unreadable_list", new Vector2(0, unreadableRows * lineHeight), false))
            {
                foreach (var unreadable in _unreadable)
                    ImGui.TextUnformatted($"{unreadable.SceneId} : {unreadable.Error}");
            }
            ImGui.EndChild();
        }
    }

    private void DrawSceneRowTable(Scene scene, bool busy, Guid? activeId, HashSet<Guid> pendingIds, float scale)
    {
        ImGui.PushID($"scene-{scene.Id}");
        ImGui.TableNextRow();

        var style = ImGui.GetStyle();
        var local = TimeZoneInfo.ConvertTime(scene.StartedAt, TimeZoneInfo.Local);
        var isActive = activeId == scene.Id;
        var hasPending = pendingIds.Contains(scene.Id);
        var motif = BlockedMotif(busy, isActive, hasPending);
        var blocked = motif is not null;

        // Date : point rouge dessiné devant la scène en cours, date courte #C9C9D1,
        // heure au survol.
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        if (isActive)
        {
            DrawDot(UiColors.RecordingDot, scale);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
        }
        ImGui.TextColored(UiColors.CellDimText, local.ToString("dd/MM/yyyy"));
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(local.ToString("HH:mm"));

        // Titre en blanc, Lieu en #C9C9D1 : coupés avec « … », complets au survol.
        ImGui.TableNextColumn();
        DrawCellText(scene.Title, UiColors.CellTitleText);
        ImGui.TableNextColumn();
        DrawCellText(scene.Place, UiColors.CellDimText);

        // Lignes : compteur aligné à DROITE dans la colonne.
        ImGui.TableNextColumn();
        var countText = scene.EntryCount.ToString();
        var countWidth = ImGui.CalcTextSize(countText).X;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetColumnWidth() - style.CellPadding.X - countWidth);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(countText);

        // Actions : [Lire] [Exporter] et une icône « … » ouvrant un menu.
        ImGui.TableNextColumn();
        if (ImGui.Button(Strings.ReadButton))
            _plugin.OpenSceneReader(scene.Id, scene.Title);
        ImGui.SameLine();
        if (ImGui.Button(Strings.ExportButton))
            _plugin.OpenSceneExport(scene.Id, scene.Title);
        ImGui.SameLine();
        DrawActionsMenu(scene, blocked, motif);

        ImGui.PopID();
    }

    /// <summary>Texte de cellule coloré, coupé avec « … », complet au survol s'il est tronqué.</summary>
    private static void DrawCellText(string text, Vector4 color)
    {
        ImGui.AlignTextToFramePadding();
        var fitted = MainWindowModel.FitText(text, ImGui.GetContentRegionAvail().X, t => ImGui.CalcTextSize(t).X);
        ImGui.TextColored(color, fitted);
        if (fitted != text && ImGui.IsItemHovered())
            ImGui.SetTooltip(text);
    }

    /// <summary>Menu « … » : Renommer, Supprimer (en rouge). Mêmes blocages qu'avant, motif au survol.</summary>
    private void DrawActionsMenu(Scene scene, bool blocked, string? motif)
    {
        // IconButton : le glyphe est dessiné avec la police d'icônes, pas la police du
        // texte. Taille explicite (carré = hauteur de frame) pour que la colonne
        // Actions soit à la largeur exacte des boutons.
        if (ImGuiComponents.IconButton("##actions", FontAwesomeIcon.EllipsisH, new Vector2(ImGui.GetFrameHeight())))
            ImGui.OpenPopup("##actions_menu");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Strings.ActionsTooltip);

        if (ImGui.BeginPopup("##actions_menu"))
        {
            // Renommer : drapeau posé, popup ouverte APRÈS EndPopup (règle des popups).
            if (ImGui.MenuItem(Strings.MenuRename, false, !blocked))
            {
                _renameRequested = scene;
                ImGui.CloseCurrentPopup();
            }
            // IsItemHovered est faux sur un élément DÉSACTIVÉ : AllowWhenDisabled.
            if (motif is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(motif);

            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.DangerText);
            if (ImGui.MenuItem(Strings.DeleteButton, false, !blocked))
            {
                _deleteRequested = scene;
                ImGui.CloseCurrentPopup();
            }
            ImGui.PopStyleColor();
            if (motif is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(motif);

            ImGui.EndPopup();
        }
    }

    private static string? BlockedMotif(bool busy, bool isActive, bool hasPending)
    {
        if (busy)
            return Strings.BlockedBusy;
        if (isActive)
            return Strings.BlockedActiveScene;
        if (hasPending)
            return Strings.BlockedPendingEntries;
        return null;
    }

    // ---------------------------------------------------------------- Popups (lot 8.1)

    /// <summary>Renommage dans une popup (titre, lieu), ouverte au niveau de la fenêtre.</summary>
    private void DrawRenamePopup(bool busy)
    {
        if (!_renameOpen)
            return;

        if (ImGui.BeginPopupModal(RenamePopupId, ref _renameOpen, ImGuiWindowFlags.AlwaysAutoResize))
        {
            var scale = ImGuiHelpers.GlobalScale;
            ImGui.TextUnformatted(Strings.RenamePopupTitle);
            ImGui.TextUnformatted(Strings.TitleLabel);
            ImGui.SetNextItemWidth(260f * scale);
            ImGui.InputText("##rename_title", ref _renameTitle, 100);
            ImGui.TextUnformatted(Strings.PlaceLabel);
            ImGui.SetNextItemWidth(260f * scale);
            ImGui.InputText("##rename_place", ref _renamePlace, 100);

            DisabledButton(Strings.ValidateButton, busy, () =>
            {
                var id = _renamingId;
                var title = _renameTitle;
                var place = _renamePlace;
                _renameOpen = false;
                _renamingId = null;
                ImGui.CloseCurrentPopup();
                if (id is not null)
                    _plugin.RunUiAction(() => _plugin.RenameScene.ExecuteAsync(id.Value, title, place), RequestLoad);
            });
            ImGui.SameLine();
            if (ImGui.Button(Strings.CancelButton))
            {
                _renameOpen = false;
                _renamingId = null;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
    }

    private void DrawDeleteModal(bool busy)
    {
        if (_deleteConfirmId is not { } deleteId)
            return;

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

    /// <summary>
    /// Ouvre la fenêtre sur l'onglet Réglages (OpenConfigUi, /scenelog config).
    /// Ouvre TOUJOURS, sans bascule : un clic ne doit pas fermer la fenêtre.
    /// </summary>
    public void OpenSettings()
    {
        _activeTab = MainTab.Settings;
        IsOpen = true;
    }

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
        // PlaceChange (lot 5.4) est exclu des réglages : ce n'est pas un canal de chat.
        // Même règle pour les canaux à masquer du lot 6.
        foreach (var channel in Enum.GetValues<SceneChannel>().Where(c => c != SceneChannel.PlaceChange))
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
        => DisabledButton(label, disabled, onClick, Vector2.Zero);

    /// <summary>Bouton éventuellement désactivé, avec taille explicite (Vector2.Zero = automatique).</summary>
    private static void DisabledButton(string label, bool disabled, Action onClick, Vector2 size)
    {
        if (disabled)
            ImGui.BeginDisabled();
        var clicked = ImGui.Button(label, size);
        if (disabled)
            ImGui.EndDisabled();
        if (clicked && !disabled)
            onClick();
    }
}
