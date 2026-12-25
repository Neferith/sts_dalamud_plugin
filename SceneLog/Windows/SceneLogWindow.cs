using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using System.Numerics;

namespace SceneLog.Windows;

/// <summary>
/// Base commune des fenêtres SceneLog : contraintes partagées, opacité, marges
/// et thème. Chaque fenêtre conserve ses dimensions et dessine son contenu dans
/// <see cref="DrawContent"/>.
/// </summary>
public abstract class SceneLogWindow : Window
{
    /// <summary>Initialise les paramètres communs et les dimensions de la fenêtre.</summary>
    /// <param name="name">Titre et identifiant ImGui de la fenêtre.</param>
    /// <param name="minimumSize">Taille minimale, mise à l'échelle par Window.</param>
    /// <param name="size">Taille initiale, mise à l'échelle par Window.</param>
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

    /// <summary>Couleur de fond supplémentaire, null pour le fond du thème commun.</summary>
    protected virtual Vector4? WindowBackground => null;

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
        var background = WindowBackground;
        UiTheme.Push();
        if (background.HasValue)
            ImGui.PushStyleColor(ImGuiCol.WindowBg, background.Value);
        try
        {
            DrawContent();
        }
        finally
        {
            if (background.HasValue)
                ImGui.PopStyleColor();
            UiTheme.Pop();
        }
    }

    /// <summary>Dessine le contenu propre à la fenêtre, sous le thème commun.</summary>
    protected abstract void DrawContent();
}
