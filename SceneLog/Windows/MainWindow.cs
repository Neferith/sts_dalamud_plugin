using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SceneLog.Resources;
using SceneLog.ViewModels;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre principale : assemble les vues et conserve le thème, les erreurs, le
/// rappel, les onglets et les updates. Les états et actions viennent des view models.
/// </summary>
public sealed class MainWindow : Window
{
    private readonly MainViewModel _main;
    private readonly RecordingViewModel _recording;
    private readonly ParticipantsViewModel _participants;
    private readonly LibraryViewModel _library;
    private readonly RecordingView _recordingView;
    private readonly LibraryView _libraryView;
    private readonly SettingsView _settingsView;
    private readonly BannerView _bannerView;

    /// <summary>Initialise la fenêtre et ses vues.</summary>
    /// <remarks>
    /// Window applique déjà ImGuiHelpers.GlobalScale à Size et SizeConstraints ;
    /// le facteur ne sert que pour les tailles utilisées dans Draw().
    /// </remarks>
    public MainWindow(
        MainViewModel main,
        RecordingViewModel recording,
        ParticipantsViewModel participants,
        LibraryViewModel library,
        SettingsViewModel settings)
        : base(Strings.MainWindowTitle)
    {
        _main = main;
        _recording = recording;
        _participants = participants;
        _library = library;
        var participantsView = new ParticipantsView(participants);
        _recordingView = new RecordingView(recording, participantsView);
        _libraryView = new LibraryView(library);
        _settingsView = new SettingsView(settings);
        _bannerView = new BannerView(main);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(560, 420),
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = new Vector2(760, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        BgAlpha = 0.97f;
    }

    /// <inheritdoc/>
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
        _recording.OnOpened();
    }

    /// <inheritdoc/>
    public override void Draw()
    {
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
        _recording.Update();
        _participants.Update();

        foreach (var error in _main.Errors)
            ImGui.TextColored(UiColors.Error, error);

        DrawReminder();
        DrawTabs();
        ImGui.Dummy(new Vector2(0, 12f * ImGuiHelpers.GlobalScale));
        if (_bannerView.Draw())
            ImGui.Dummy(new Vector2(0, 12f * ImGuiHelpers.GlobalScale));

        switch (_main.Tab)
        {
            case MainTab.Recording:
                _recordingView.DrawRecordingTab();
                break;
            case MainTab.Library:
                _library.Update();
                _libraryView.Draw();
                break;
            case MainTab.Settings:
                _settingsView.Draw();
                break;
        }

        _libraryView.DrawPopups();
    }

    private void DrawTabs()
    {
        var s = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var rowStart = ImGui.GetCursorScreenPos();
        var rowWidth = ImGui.GetContentRegionAvail().X;

        DrawTab(Strings.TabRecording, MainTab.Recording);
        ImGui.SameLine(0f, 4f * s);
        DrawTab(Strings.TabLibrary, MainTab.Library);
        ImGui.SameLine(0f, 4f * s);
        DrawTab(Strings.TabSettings, MainTab.Settings);

        var bottom = ImGui.GetItemRectMax().Y;
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(rowStart.X, bottom),
            new Vector2(rowStart.X + rowWidth, bottom),
            ImGui.GetColorU32(ImGuiCol.Separator),
            1f * s);
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() - style.ItemSpacing.Y + 1f * s);
    }

    private void DrawTab(string label, MainTab tab)
    {
        var s = ImGuiHelpers.GlobalScale;
        var active = _main.Tab == tab;
        var size = new Vector2(ImGui.CalcTextSize(label).X + 28f * s, 36f * s);

        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.TabHoveredBackground);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.TabHoveredBackground);
        ImGui.PushStyleColor(ImGuiCol.Text, active ? UiColors.TabActiveText : UiColors.LabelText);
        if (ImGui.Button(label, size))
            _main.SelectTab(tab);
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

    /// <summary>Ouvre toujours la fenêtre sur l'onglet Réglages.</summary>
    public void OpenSettings()
    {
        _main.SelectTab(MainTab.Settings);
        IsOpen = true;
    }

    private void DrawReminder()
    {
        if (!_main.IsReminderVisible)
            return;

        ImGui.TextWrapped(Strings.ReminderIntroLabel);
        ImGui.TextWrapped(Strings.ReminderText);
        if (ImGui.Button(Strings.ReminderCopyButton))
            ImGui.SetClipboardText(Strings.ReminderText);
        ImGui.SameLine();
        if (ImGui.Button(Strings.ReminderCloseButton))
            _main.DismissReminder();
        ImGui.Separator();
    }
}
