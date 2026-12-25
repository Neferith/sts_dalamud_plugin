using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SceneLog.Di;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre de lecture d'une scène : durée de vie du view model, marges, thème,
/// en-tête, erreurs et assemblage des vues. Une seule fenêtre change de scène ;
/// chaque ouverture crée un nouveau view model et de nouvelles vues.
/// </summary>
public sealed class SceneWindow : Window, IDisposable
{
    private static readonly Vector4 ColError = UiColors.Error;

    private readonly IViewModelFactory _factory;
    private SceneViews? _views;

    /// <summary>View model, vues et état graphique partagé par la scène ouverte.</summary>
    private sealed class SceneViews
    {
        public SceneViewModel ViewModel { get; }
        public SceneRowMenu RowMenu { get; }
        public SceneRowsView RowsView { get; }
        public SceneOptionsPanel OptionsPanel { get; }
        public bool OptionsOpen = true;

        public SceneViews(SceneViewModel vm)
        {
            ViewModel = vm;
            RowMenu = new SceneRowMenu(vm);
            RowsView = new SceneRowsView(vm, RowMenu);
            OptionsPanel = new SceneOptionsPanel(vm);
        }
    }

    /// <summary>Initialise une nouvelle instance de la fenêtre lecture.</summary>
    public SceneWindow(IViewModelFactory factory)
        : base(Strings.SceneReaderTitle)
    {
        _factory = factory;
        // Pas de facteur GlobalScale ici : Window l'applique déjà (WindowHost.cs).
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(620, 420),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(980, 660);
        SizeCondition = ImGuiCond.FirstUseEver;
        BgAlpha = 0.97f;
    }

    /// <inheritdoc/>
    /// <remarks>Marges 16 x 12 (à l'échelle), comme MainWindow : poussées AVANT Draw.</remarks>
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

    /// <summary>Ouvre la scène avec un NOUVEAU view model et de NOUVELLES vues.</summary>
    public void OpenScene(Guid sceneId, string title)
    {
        _views?.ViewModel.Dispose();
        var vm = _factory.MakeSceneViewModel(sceneId, title);
        _views = new SceneViews(vm);
        IsOpen = true;
        vm.Start();
    }

    /// <summary>Libère le view model à la fermeture du plugin, pas à la fermeture de la fenêtre.</summary>
    public void Dispose()
    {
        _views?.ViewModel.Dispose();
        _views = null;
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        if (_views is not { } views)
            return;

        UiTheme.Push();
        ImGui.PushStyleColor(ImGuiCol.WindowBg, UiColors.ReaderBackground);
        try
        {
            DrawContent(views);
        }
        finally
        {
            ImGui.PopStyleColor();
            UiTheme.Pop();
        }
    }

    private void DrawContent(SceneViews views)
    {
        var vm = views.ViewModel;
        vm.Update();
        DrawHeader(views);

        if (vm.IgnoredLines > 0)
            ImGui.TextUnformatted(string.Format(Strings.IgnoredLinesLabel, vm.IgnoredLines));
        if (vm.LoadError is not null)
            ImGui.TextColored(ColError, vm.LoadError);
        if (vm.ModificationError is not null)
            ImGui.TextColored(ColError, vm.ModificationError);

        var s = ImGuiHelpers.GlobalScale;
        var avail = ImGui.GetContentRegionAvail();
        var gap = 8f * s;
        var panelWidth = views.OptionsOpen ? 290f * s : 0f;
        views.RowsView.DrawRowsZone(avail.X - panelWidth - (views.OptionsOpen ? gap : 0f), avail.Y);
        if (views.OptionsOpen)
        {
            ImGui.SameLine(0f, gap);
            views.OptionsPanel.DrawOptionsPanel(avail.Y);
        }

        // Popups au niveau de la fenêtre, après les deux zones et hors de tout child.
        views.RowMenu.Draw();
    }

    private void DrawHeader(SceneViews views)
    {
        var vm = views.ViewModel;
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        var searchWidth = 230f * s;
        var controlsWidth = searchWidth + style.ItemSpacing.X
            + UiTheme.MeasureButtonsWidth(Strings.OptionsButton) + style.ItemSpacing.X
            + UiTheme.MeasureButtonsWidth(Strings.ExportButton);

        var availWidth = ImGui.GetContentRegionAvail().X;
        var titleWidth = Math.Max(0f, availWidth - controlsWidth - style.ItemSpacing.X);
        var title = MainWindowModel.FitText(vm.Title, titleWidth, t => ImGui.CalcTextSize(t).X);
        if (vm.IsCurrentScene)
        {
            UiTheme.DrawDot(UiColors.RecordingDot, s);
            ImGui.SameLine();
        }
        ImGui.TextColored(UiColors.CellTitleText, title);

        UiTheme.AlignRight(controlsWidth);
        ImGui.SetNextItemWidth(searchWidth);
        var search = vm.SearchQuery;
        if (ImGui.InputTextWithHint("##reader_search", Strings.ReaderSearchHint, ref search, 100))
            vm.SearchQuery = search;
        ImGui.SameLine();
        var optionsOpen = views.OptionsOpen;
        if (optionsOpen)
            ImGui.PushStyleColor(ImGuiCol.Button, UiColors.SourceActiveBackground);
        if (ImGui.Button(Strings.OptionsButton))
            views.OptionsOpen = !views.OptionsOpen;
        if (optionsOpen)
            ImGui.PopStyleColor();
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.MainButton);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.MainButtonHovered);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.MainButtonActive);
        if (ImGui.Button(Strings.ExportButton))
            vm.OpenExport();
        ImGui.PopStyleColor(3);

        ImGui.TextColored(UiColors.LabelText, vm.Subtitle);
    }
}
