using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using SceneLog.Domain.Capture;
using SceneLog.Resources;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre principale du plugin : état de la scène en cours et erreurs.
/// Les erreurs s'affichent ici, jamais dans le chat.
/// </summary>
public sealed class MainWindow : Window
{
    private static readonly Vector4 ColError = new(0.64f, 0.17f, 0.17f, 1f);

    private readonly Plugin _plugin;

    /// <summary>Initialise une nouvelle instance de la fenêtre principale.</summary>
    /// <param name="plugin">Plugin propriétaire, pour lire l'état.</param>
    public MainWindow(Plugin plugin)
        : base(Strings.MainWindowTitle)
    {
        _plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(320, 120),
            MaximumSize = new Vector2(800, 600),
        };
        Size = new Vector2(420, 180);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        var recorder = _plugin.Recorder;
        var state = recorder.State;
        var scene = recorder.CurrentScene;

        if (state == RecorderState.Idle)
        {
            ImGui.TextWrapped(Strings.MainWindowPlaceholder);
        }
        else
        {
            var stateLabel = state == RecorderState.Recording ? Strings.StateRecording : Strings.StatePaused;
            ImGui.Text($"{stateLabel} — {scene?.Title}");
            ImGui.Text($"{Strings.EntriesLabel} : {scene?.EntryCount ?? 0}");
        }

        // Erreurs dans la fenêtre, jamais dans le chat.
        if (!string.IsNullOrEmpty(_plugin.LastCommandError))
            ImGui.TextColored(ColError, _plugin.LastCommandError);
        if (!string.IsNullOrEmpty(_plugin.StartupWarning))
            ImGui.TextColored(ColError, _plugin.StartupWarning);
        if (!string.IsNullOrEmpty(_plugin.WriteQueue.LastError))
            ImGui.TextColored(ColError, _plugin.WriteQueue.LastError);
    }
}
