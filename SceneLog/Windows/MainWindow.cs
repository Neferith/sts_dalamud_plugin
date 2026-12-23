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
    private IReadOnlyList<PlayerCandidate> _nearbyCandidates = [];
    private string _candidateQuery = string.Empty;

    // Source de candidats de la colonne « Ajouter » (lot 8.2) : un seul actif,
    // « Ont parlé » par défaut. Autour et Équipe ne sont lus qu'au clic.
    private CandidateSource _candidateSource = CandidateSource.Spoken;

    private enum MainTab { Recording, Library, Settings }

    /// <summary>Contexte de la section participants : avant le démarrage ou pendant la scène.</summary>
    private enum ParticipantContext { BeforeStart, DuringScene }

    /// <summary>Source de la liste d'ajout de participants (lot 8.2).</summary>
    private enum CandidateSource { Spoken, Nearby, Party }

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
        // 12 px sous les onglets, avant le bandeau ou le contenu (lot 8.2, finitions 8.1).
        ImGui.Dummy(new Vector2(0, 12f * ImGuiHelpers.GlobalScale));
        if (DrawBanner(busy))
            ImGui.Dummy(new Vector2(0, 12f * ImGuiHelpers.GlobalScale));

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
    /// porte les couleurs du bouton principal. Retourne vrai si le bandeau est dessiné.
    /// </summary>
    private bool DrawBanner(bool busy)
    {
        var recorder = _plugin.Recorder;
        var scene = recorder.CurrentScene;
        if (recorder.ActiveSceneId is not { } activeId || scene is null || scene.Id != activeId)
            return false;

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
        return true;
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
                    ParticipantContext.DuringScene,
                    reservedBottom: 0f);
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
            var blockHeight = LastSceneBlockHeight();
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

        VSpace(s);

        // Colonnes de participants (lot 8.2) : tout l'espace restant MOINS la place
        // réservée en bas (case de rattrapage, bouton « Démarrer », « Dernière scène »),
        // pour que ces commandes restent visibles à 760 x 600.
        var buffered = recorder.BufferedCount;
        var hasLastScene = MainWindowModel.LastFinishedScene(_scenes) is not null;
        DrawParticipantsSection(
            _pendingMode,
            _pendingParticipants,
            setMode: m => _pendingMode = m,
            add: sp =>
            {
                if (!_pendingParticipants.Any(p => p.Matches(sp)))
                    _pendingParticipants.Add(sp);
            },
            remove: sp => _pendingParticipants.RemoveAll(p => p.Matches(sp)),
            busy,
            ParticipantContext.BeforeStart,
            ReservedBottomHeight(buffered > 0, hasLastScene));

        // Case du tampon APRÈS les colonnes (sa place est réservée en bas). Masquée si
        // le tampon est vide ; dans ce cas, démarrer sans le reprendre, et PAS de Dummy
        // en trop : un seul espace de 14 px avant le bouton.
        if (buffered > 0)
        {
            VSpace(s);
            // « ### » : identifiant ImGui fixe, le compteur change le texte affiché.
            var label = string.Format(
                Strings.IncludeRecentLabel,
                _plugin.Configuration.GetClampedBufferMinutes(),
                MainWindowModel.CountLabel(buffered, Strings.MessageSingular, Strings.MessagePlural)) + "###include_recent";
            ImGui.Checkbox(label, ref _includeRecent);
            VSpace(s);
        }
        else
        {
            _includeRecent = false;
            VSpace(s);
        }

        // Bouton principal : rouge foncé, pleine largeur, 44 px de haut (à l'échelle),
        // un seul par écran.
        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
        DisabledButton(Strings.StartRecordingButton, busy, StartScene, new Vector2(ImGui.GetContentRegionAvail().X, 44f * s));
        ImGui.PopStyleColor(3);
    }

    /// <summary>
    /// Hauteur réservée EN BAS de l'onglet Enregistrement avant le démarrage : case de
    /// rattrapage (si visible), bouton « Démarrer » et bloc « Dernière scène » (s'il y
    /// en a une). Les colonnes de participants prennent tout l'espace restant moins
    /// cette réserve (200 px au minimum), pour que ces commandes restent visibles.
    /// </summary>
    private float ReservedBottomHeight(bool bufferVisible, bool hasLastScene)
    {
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        // VSpace = Dummy de 14 px : il consomme 14 px PLUS ItemSpacing.Y.
        var vSpace = 14f * s + style.ItemSpacing.Y;

        var height = vSpace; // espace avant la case (ou avant le bouton s'il n'y en a pas)
        if (bufferVisible)
            height += ImGui.GetFrameHeightWithSpacing() + vSpace; // case + espace
        height += 44f * s + style.ItemSpacing.Y; // bouton Démarrer + espacement
        if (hasLastScene)
            height += LastSceneBlockHeight();
        return height;
    }

    /// <summary>Hauteur du bloc « Dernière scène » : HSeparator (Dummy + espacement), en-tête, ligne de boutons.</summary>
    private static float LastSceneBlockHeight()
    {
        var style = ImGui.GetStyle();
        return 2f * style.ItemSpacing.Y
            + ImGui.GetTextLineHeightWithSpacing()
            + ImGui.GetFrameHeightWithSpacing();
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
                _candidateSource = CandidateSource.Spoken;
                _partyCandidates = [];
                _nearbyCandidates = [];
                _plugin.NotifySceneStarted();
            });
    }

    /// <summary>« Dernière scène » : séparateur aux marges du contenu, libellé #B9B9C2, titre et compteur, boutons collés à droite.</summary>
    private void DrawLastScene(Scene last)
    {
        var style = ImGui.GetStyle();
        HSeparator();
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

    // ---------------------------------------------------------------- Participants (lot 8.2)

    /// <summary>
    /// Section « Qui enregistrer ? » (lot 8.2) : libellé #B9B9C2 puis deux boutons
    /// radio (« Tout le monde », « Seulement les participants choisis ») qui remplacent
    /// l'ancienne liste déroulante — sur UNE ligne pendant une scène, l'un sous l'autre
    /// avant le démarrage. En mode « choisis », deux colonnes : « Enregistrés (N) » à
    /// gauche, « Ajouter » à droite. Comportement inchangé : passer en « choisis »
    /// pendant une scène préremplit la liste (use case, joueur local transmis).
    /// </summary>
    private void DrawParticipantsSection(
        ParticipantMode mode,
        IReadOnlyList<Speaker> participants,
        Action<ParticipantMode> setMode,
        Action<Speaker> add,
        Action<Speaker> remove,
        bool busy,
        ParticipantContext context,
        float reservedBottom)
    {
        ImGui.TextColored(UiColors.LabelText, Strings.WhoRecordLabel);

        if (context == ParticipantContext.DuringScene)
        {
            // Sur UNE ligne pendant une scène.
            if (UiTheme.Radio("##mode_everyone", Strings.ModeEveryoneLabel, mode == ParticipantMode.Everyone))
                setMode(ParticipantMode.Everyone);
            ImGui.SameLine();
            if (UiTheme.Radio("##mode_selected", Strings.ModeSelectedLabel, mode == ParticipantMode.Selected))
                setMode(ParticipantMode.Selected);
        }
        else
        {
            // L'un sous l'autre avant le démarrage.
            if (UiTheme.Radio("##mode_everyone", Strings.ModeEveryoneLabel, mode == ParticipantMode.Everyone))
                setMode(ParticipantMode.Everyone);
            if (UiTheme.Radio("##mode_selected", Strings.ModeSelectedLabel, mode == ParticipantMode.Selected))
                setMode(ParticipantMode.Selected);
        }

        if (mode != ParticipantMode.Selected)
            return;

        // Deux colonnes : tout l'espace restant moins la réserve du bas, 200 px minimum.
        // Marge de 2 px anti-arrondi : sans elle, un dépassement d'une fraction de pixel
        // afficherait une barre de défilement sur la fenêtre (760 x 600).
        var s = ImGuiHelpers.GlobalScale;
        var columnsHeight = Math.Max(200f * s, ImGui.GetContentRegionAvail().Y - reservedBottom - 2f * s);
        DrawParticipantColumns(participants, add, remove, busy, context, columnsHeight);
    }

    /// <summary>
    /// Deux colonnes de même largeur (fond #1B1B1E, marges 14 x 12, 14 px entre les
    /// deux) : « Enregistrés (N) » à gauche, « Ajouter » à droite. Les listes défilent
    /// dans leur colonne ; titres et textes du bas restent fixes.
    /// </summary>
    private void DrawParticipantColumns(
        IReadOnlyList<Speaker> participants,
        Action<Speaker> add,
        Action<Speaker> remove,
        bool busy,
        ParticipantContext context,
        float height)
    {
        var s = ImGuiHelpers.GlobalScale;
        var colWidth = (ImGui.GetContentRegionAvail().X - 14f * s) / 2f;

        ImGui.PushStyleColor(ImGuiCol.ChildBg, UiColors.ColumnBackground);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12) * s);

        if (ImGui.BeginChild("##enrolled_col", new Vector2(colWidth, height), false, ImGuiWindowFlags.AlwaysUseWindowPadding))
            DrawEnrolledColumn(participants, remove, busy);
        ImGui.EndChild();

        ImGui.SameLine(0f, 14f * s);

        if (ImGui.BeginChild("##add_col", new Vector2(colWidth, height), false, ImGuiWindowFlags.AlwaysUseWindowPadding))
            DrawAddColumn(participants, add, busy, context);
        ImGui.EndChild();

        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
    }

    /// <summary>
    /// Colonne gauche « Enregistrés (N) » : première ligne TOUJOURS le joueur local
    /// (avec « vous », sans bouton, compté dans N, même absent de la liste ou inconnu
    /// hors connexion), puis chaque participant avec « Retirer » à droite. En bas,
    /// fixe : « Les autres messages ne sont pas gardés. ». Seul le milieu défile.
    /// </summary>
    private void DrawEnrolledColumn(IReadOnlyList<Speaker> participants, Action<Speaker> remove, bool busy)
    {
        var style = ImGui.GetStyle();
        var contentHeight = ImGui.GetContentRegionAvail().Y;
        var contentWidth = ImGui.GetContentRegionAvail().X;
        var rows = ParticipantsModel.BuildEnrolledRows(participants, _plugin.GetLocalPlayerSpeaker());

        // Titre fixe (blanc).
        var header = string.Format(Strings.EnrolledHeader, rows.Count);
        ImGui.TextColored(UiColors.CellTitleText, header);
        var headerHeight = ImGui.CalcTextSize(header).Y + style.ItemSpacing.Y;

        // Pied fixe (#B9B9C2), hauteur mesurée avec retour à la ligne.
        var footerHeight = ImGui.CalcTextSize(Strings.EnrolledFooterHint, false, contentWidth).Y + style.ItemSpacing.Y;

        // Liste défilante entre les deux.
        var listHeight = Math.Max(0f, contentHeight - headerHeight - footerHeight);
        if (ImGui.BeginChild("##enrolled_list", new Vector2(0, listHeight), false))
        {
            foreach (var row in rows)
            {
                var removable = row.CanRemove && row.Speaker is not null;
                DrawPersonRow(
                    // Identifiant par Speaker.Key (« Nom@Monde ») : deux homonymes de
                    // mondes différents ne partagent plus le même identifiant ImGui.
                    row.Speaker is not null ? $"enrolled-{row.Speaker.Key}" : "enrolled-local",
                    row.DisplayName,
                    row.World,
                    dimSuffix: null,
                    removable ? Strings.RemoveButton : null,
                    busy,
                    removable ? () => remove(row.Speaker!) : null);
            }
        }
        ImGui.EndChild();

        ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
        ImGui.TextWrapped(Strings.EnrolledFooterHint);
        ImGui.PopStyleColor();
    }

    /// <summary>
    /// Colonne droite « Ajouter » : trois boutons de source (« Ont parlé », « Autour »,
    /// « Équipe » — un seul actif, fond #5B5B64, « Ont parlé » par défaut), recherche
    /// au-dessus de la liste pour les trois sources, icône Actualiser. Autour et Équipe
    /// sont lus sur le fil du jeu AU CLIC (source ou Actualiser), jamais à chaque image.
    /// Chaque personne : nom, monde, distance pour « Autour », « Ajouter » à droite ;
    /// les personnes déjà choisies n'y sont pas. Liste vide : « Personne à ajouter. ».
    /// Pendant une scène, sous « Ont parlé » : « Leurs messages passés ne sont pas
    /// récupérables. » (texte fixe).
    /// </summary>
    private void DrawAddColumn(IReadOnlyList<Speaker> chosen, Action<Speaker> add, bool busy, ParticipantContext context)
    {
        var style = ImGui.GetStyle();
        var contentHeight = ImGui.GetContentRegionAvail().Y;
        var contentWidth = ImGui.GetContentRegionAvail().X;
        var fixedHeight = 0f;

        // Titre fixe (blanc).
        ImGui.TextColored(UiColors.CellTitleText, Strings.AddColumnHeader);
        fixedHeight += ImGui.CalcTextSize(Strings.AddColumnHeader).Y + style.ItemSpacing.Y;

        // Trois boutons de source, un seul actif.
        DrawSourceButton(CandidateSource.Spoken, Strings.SourceSpokenLabel);
        ImGui.SameLine();
        DrawSourceButton(CandidateSource.Nearby, Strings.SourceNearbyLabel);
        ImGui.SameLine();
        DrawSourceButton(CandidateSource.Party, Strings.SourcePartyLabel);
        fixedHeight += ImGui.GetFrameHeightWithSpacing();

        // Pendant une scène, sous « Ont parlé » : avertissement fixe.
        if (context == ParticipantContext.DuringScene && _candidateSource == CandidateSource.Spoken)
        {
            fixedHeight += ImGui.CalcTextSize(Strings.OutOfSelectionHint, false, contentWidth).Y + style.ItemSpacing.Y;
            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
            ImGui.TextWrapped(Strings.OutOfSelectionHint);
            ImGui.PopStyleColor();
        }

        // Recherche au-dessus de la liste (trois sources) + icône Actualiser.
        var iconSize = ImGui.GetFrameHeight();
        ImGui.SetNextItemWidth(contentWidth - iconSize - style.ItemSpacing.X);
        ImGui.InputTextWithHint("##candidate_search", Strings.CandidateSearchHint, ref _candidateQuery, 100);
        ImGui.SameLine();
        if (ImGuiComponents.IconButton("##refresh_candidates", FontAwesomeIcon.SyncAlt, new Vector2(iconSize)))
            LoadCandidates();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Strings.RefreshButton);
        fixedHeight += ImGui.GetFrameHeightWithSpacing();

        // Liste défilante.
        var listHeight = Math.Max(0f, contentHeight - fixedHeight);
        if (ImGui.BeginChild("##candidate_list", new Vector2(0, listHeight), false))
        {
            var candidates = CurrentCandidates(chosen, context);
            if (candidates.Count == 0)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
                ImGui.TextUnformatted(Strings.NoCandidateLabel);
                ImGui.PopStyleColor();
            }
            else
            {
                foreach (var candidate in candidates)
                {
                    DrawPersonRow(
                        $"cand-{candidate.Speaker.Key}",
                        candidate.Speaker.Name,
                        candidate.Speaker.World,
                        candidate.Distance is not null ? $"{candidate.Distance.Value:0} m" : null,
                        Strings.AddButton,
                        busy,
                        () => add(candidate.Speaker));
                }
            }
        }
        ImGui.EndChild();
    }

    /// <summary>Bouton de source : un seul actif (fond #5B5B64). Clic = change de source et recharge.</summary>
    private void DrawSourceButton(CandidateSource source, string label)
    {
        var active = _candidateSource == source;
        if (active)
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.SourceActiveBackground);
        if (ImGui.Button(label))
        {
            _candidateSource = source;
            LoadCandidates();
        }
        if (active)
            ImGui.PopStyleColor();
    }

    /// <summary>
    /// Recharge les candidats de la source courante. Autour et Équipe : lecture sur le
    /// fil du jeu, AU CLIC SEULEMENT (bouton de source ou icône Actualiser), jamais à
    /// chaque image ; copies pures, aucune référence aux objets du jeu conservée.
    /// « Ont parlé » lit les listes en mémoire du recorder.
    /// </summary>
    private void LoadCandidates()
    {
        switch (_candidateSource)
        {
            case CandidateSource.Nearby:
                _nearbyCandidates = _plugin.GetNearbyPlayers();
                break;
            case CandidateSource.Party:
                _partyCandidates = _plugin.GetPartyMembers();
                break;
        }
    }

    /// <summary>Candidat affiché dans la colonne « Ajouter ».</summary>
    private sealed record CandidateRow(Speaker Speaker, float? Distance);

    /// <summary>Candidats de la source courante, déjà filtrés (choisis exclus, recherche sans accents).</summary>
    private List<CandidateRow> CurrentCandidates(IReadOnlyList<Speaker> chosen, ParticipantContext context)
    {
        var local = _plugin.GetLocalPlayerSpeaker();
        switch (_candidateSource)
        {
            case CandidateSource.Spoken:
                // Avant le démarrage : personnes du tampon. Pendant la scène : hors sélection.
                var spoken = context == ParticipantContext.DuringScene
                    ? _plugin.Recorder.OutOfSelectionSpeakers
                    : _plugin.Recorder.RecentBufferSpeakers;
                return ParticipantsModel.FilterSpokenCandidates(spoken, chosen, _candidateQuery)
                    .Select(sp => new CandidateRow(sp, null))
                    .ToList();
            case CandidateSource.Nearby:
                return PlayerCatalog.FilterNearby(_nearbyCandidates, local, chosen, _candidateQuery)
                    .Select(c => new CandidateRow(new Speaker(c.Name, c.World), c.Distance))
                    .ToList();
            default:
                return PlayerCatalog.FilterParty(_partyCandidates, local, chosen, _candidateQuery)
                    .Select(c => new CandidateRow(new Speaker(c.Name, c.World), null))
                    .ToList();
        }
    }

    /// <summary>
    /// Ligne d'une personne dans une colonne : AlignTextToFramePadding, nom long coupé
    /// avec « … » (nom complet au survol), monde en #B9B9C2, suffixe en retrait
    /// (distance), bouton à droite, trait fin dessous sur toute la largeur.
    /// </summary>
    private static void DrawPersonRow(
        string id,
        string displayName,
        string? world,
        string? dimSuffix,
        string? buttonLabel,
        bool buttonDisabled,
        Action? onButton)
    {
        var style = ImGui.GetStyle();
        ImGui.PushID(id);
        var rowStart = ImGui.GetCursorScreenPos();
        var rowWidth = ImGui.GetContentRegionAvail().X;

        var buttonWidth = buttonLabel is null ? 0f : MeasureButtonsWidth(buttonLabel);
        var worldWidth = world is null ? 0f : ImGui.CalcTextSize(world).X + style.ItemSpacing.X;
        var suffixWidth = dimSuffix is null ? 0f : ImGui.CalcTextSize(dimSuffix).X + style.ItemSpacing.X;
        var nameWidth = rowWidth - buttonWidth - worldWidth - suffixWidth
            - (buttonLabel is null ? 0f : style.ItemSpacing.X);

        ImGui.AlignTextToFramePadding();
        var fitted = MainWindowModel.FitText(displayName, Math.Max(0f, nameWidth), t => ImGui.CalcTextSize(t).X);
        ImGui.TextUnformatted(fitted);
        if (fitted != displayName && ImGui.IsItemHovered())
            ImGui.SetTooltip(displayName);

        if (world is not null)
        {
            ImGui.SameLine();
            ImGui.TextColored(UiColors.LabelText, world);
        }
        if (dimSuffix is not null)
        {
            ImGui.SameLine();
            ImGui.TextColored(UiColors.LabelText, dimSuffix);
        }

        if (buttonLabel is not null && onButton is not null)
        {
            UiTheme.AlignRight(buttonWidth);
            DisabledButton(buttonLabel, buttonDisabled, onButton);
        }

        // Trait fin dessous.
        var lineY = ImGui.GetItemRectMax().Y + 2f;
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(rowStart.X, lineY),
            new Vector2(rowStart.X + rowWidth, lineY),
            ImGui.GetColorU32(ImGuiCol.Separator),
            1f);

        ImGui.PopID();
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
        // zone réservée, colonnes redimensionnables. BordersInnerH (lignes
        // horizontales) + NoBordersInBody (Resizable force des traits verticaux dans
        // le corps ; ce flag les retire). Si les traits horizontaux disparaissent
        // aussi, les redessiner au draw list — à vérifier en jeu. Colonne Actions à
        // la largeur EXACTE des boutons (lire, exporter, icône « … » carrée = hauteur
        // de frame, + padding des cellules), le reste au titre et au lieu.
        var actionsWidth = MeasureButtonsWidth(Strings.ReadButton, Strings.ExportButton)
            + 2f * style.ItemSpacing.X
            + ImGui.GetFrameHeight()
            + 2f * style.CellPadding.X;
        var tableFlags = ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY
            | ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.NoBordersInBody;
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
        var s = ImGuiHelpers.GlobalScale;

        // Zone défilante pour tout l'onglet (lot 8.2). Largeur de contenu plafonnée
        // à 760 px (à l'échelle) : sur une fenêtre très large, cases, curseur et
        // textes d'aide restent groupés.
        if (ImGui.BeginChild("##settings_scroll", Vector2.Zero, false))
        {
            var contentWidth = Math.Min(ImGui.GetContentRegionAvail().X, 760f * s);

            // ---- Canaux enregistrés : groupes EMPILÉS, cases en table de 3 colonnes ----
            ImGui.TextColored(UiColors.CellTitleText, Strings.SettingsChannelsHeader);
            DrawChannelGroups(config, contentWidth);

            SpacedHSeparator(s);

            // ---- Rattrapage en cas d'oubli ----
            ImGui.TextColored(UiColors.CellTitleText, Strings.BufferSectionTitle);

            // Curseur 0 à 60, valeur affichée DANS le curseur (« %d min »).
            // Appliqué quand le joueur a fini de régler (IsItemDeactivatedAfterEdit),
            // borné avant application (Ctrl+clic).
            ImGui.SetNextItemWidth(contentWidth);
            ImGui.SliderInt("##buffer_slider", ref _bufferDraft, 0, 60, "%d min");
            if (ImGui.IsItemDeactivatedAfterEdit())
                _plugin.SetBufferMinutes(Math.Clamp(_bufferDraft, 0, 60));
            else if (!ImGui.IsItemActive())
                _bufferDraft = config.GetClampedBufferMinutes();

            // Aide #B9B9C2, retour à la ligne plafonné à la même largeur.
            ImGui.PushStyleColor(ImGuiCol.Text, UiColors.LabelText);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + contentWidth);
            ImGui.TextWrapped(Strings.BufferHintLabel);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();

            SpacedHSeparator(s);

            // ---- Nettoyage des nouvelles scènes ----
            ImGui.TextColored(UiColors.CellTitleText, Strings.CleaningHeader);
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
        ImGui.EndChild();
    }

    /// <summary>
    /// Les trois groupes de canaux EMPILÉS (lot 8.2, retouche) : pour chacun, le
    /// sous-titre #B9B9C2 puis ses cases dans un BeginTable de 3 colonnes de même
    /// largeur (SizingStretchSame) — plus de placement manuel au SetCursorPos, qui
    /// ne vaut que pour l'élément suivant. Largeur plafonnée (760 px à l'échelle).
    /// La liste des groupes vient de <see cref="SettingsModel"/> (testée : tout canal
    /// sauf PlaceChange y figure une seule fois). Nouvelle liste créée puis
    /// remplacement de la propriété : jamais de modification en place.
    /// </summary>
    private static void DrawChannelGroups(Configuration config, float tableWidth)
    {
        var groups = SettingsModel.ChannelGroups;

        for (var i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            ImGui.PushID($"chan_group_{i}");
            ImGui.TextColored(UiColors.LabelText, group.Title);
            if (ImGui.BeginTable($"##channels_{i}", 3, ImGuiTableFlags.SizingStretchSame, new Vector2(tableWidth, 0)))
            {
                foreach (var box in group.Channels)
                {
                    ImGui.TableNextColumn();
                    var enabled = config.GetEnabledChannels().Contains(box.Channel);
                    if (ImGui.Checkbox(box.Label, ref enabled))
                    {
                        config.EnabledChannels = config.WithChannel(box.Channel, enabled);
                        config.Save();
                    }
                }
                ImGui.EndTable();
            }
            ImGui.PopID();
        }
    }

    /// <summary>Séparateur avec 12 px (à l'échelle) avant et après (réglages, lot 8.2).</summary>
    private static void SpacedHSeparator(float s)
    {
        ImGui.Dummy(new Vector2(0, 12f * s));
        HSeparator();
        ImGui.Dummy(new Vector2(0, 12f * s));
    }

    /// <summary>
    /// Séparateur horizontal aux MÊMES marges que le contenu (tracé au draw list de
    /// la position du curseur à la largeur disponible), puis avance le curseur.
    /// </summary>
    private static void HSeparator()
    {
        var style = ImGui.GetStyle();
        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var y = pos.Y + style.ItemSpacing.Y * 0.5f;
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(pos.X, y),
            new Vector2(pos.X + width, y),
            ImGui.GetColorU32(ImGuiCol.Separator),
            1f);
        ImGui.Dummy(new Vector2(width, style.ItemSpacing.Y));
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
