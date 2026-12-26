using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace STSPlugin.Windows.Ui;

/// <summary>Fournit le thème commun et le nettoyage des styles aux fenêtres STS.</summary>
public abstract class StsWindow : Window
{
    private bool _windowStylesPushed;

    /// <summary>Initialise une fenêtre avec son nom et ses drapeaux ImGui.</summary>
    /// <param name="name">Nom et identifiant stable de la fenêtre.</param>
    /// <param name="flags">Drapeaux ImGui conservés par la fenêtre.</param>
    protected StsWindow(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None)
        : base(name, flags)
    {
    }

    /// <inheritdoc/>
    public override void PreDraw()
    {
        base.PreDraw();
        UiTheme.PushWindow();
        _windowStylesPushed = true;
    }

    /// <inheritdoc/>
    public override void Draw()
    {
        try
        {
            UiTheme.PushContent();
            try
            {
                DrawContent();
            }
            finally
            {
                UiTheme.PopContent();
            }
        }
        catch
        {
            PopWindowStyles();
            throw;
        }
    }

    /// <inheritdoc/>
    public override void PostDraw()
    {
        try
        {
            PopWindowStyles();
        }
        finally
        {
            base.PostDraw();
        }
    }

    /// <summary>Dessine le contenu propre à la fenêtre sous le thème commun.</summary>
    protected abstract void DrawContent();

    private void PopWindowStyles()
    {
        if (!_windowStylesPushed)
            return;

        _windowStylesPushed = false;
        UiTheme.PopWindow();
    }
}
