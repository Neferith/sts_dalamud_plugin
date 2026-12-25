using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>Base commune des fenêtres SceneLog : dimensions, marges, opacité et thème.</summary>
public abstract class SceneLogWindow : Window
{
    /// <summary>Initialise les paramètres communs et les dimensions mises à l'échelle par Window.</summary>
    protected SceneLogWindow(string name, Vector2 minimumSize, Vector2 size)
        : base(name)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = minimumSize,
            MaximumSize = new Vector2(1600, 1200),
        };
        Size = size;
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

    /// <summary>Dessine le contenu propre à la fenêtre, sous le thème commun.</summary>
    protected abstract void DrawContent();
}
