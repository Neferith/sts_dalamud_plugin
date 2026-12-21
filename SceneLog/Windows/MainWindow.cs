using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using SceneLog.Chat;
using SceneLog.Resources;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Fenêtre principale du plugin. Affiche pour l'instant un simple placeholder
/// et l'état de la sonde, en attendant la bibliothèque de scènes (lot 5).
/// </summary>
public sealed class MainWindow : Window
{
    private readonly ChatProbeService _probeService;

    /// <summary>Initialise une nouvelle instance de la fenêtre principale.</summary>
    /// <param name="probeService">Sonde de chat dont l'état est affiché.</param>
    public MainWindow(ChatProbeService probeService)
        : base(Strings.MainWindowTitle)
    {
        _probeService = probeService;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(320, 120),
            MaximumSize = new Vector2(800, 600),
        };
        Size = new Vector2(420, 160);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        ImGui.TextWrapped(Strings.MainWindowPlaceholder);
        ImGui.Text(_probeService.IsActive ? Strings.ProbeActive : Strings.ProbeInactive);
    }
}
