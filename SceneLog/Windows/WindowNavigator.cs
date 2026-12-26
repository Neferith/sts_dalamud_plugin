using SceneLog.Services;
using System;

namespace SceneLog.Windows;

/// <summary>Navigation vers les fenêtres réelles, créées après les services qui dépendent du navigateur.</summary>
public sealed class WindowNavigator : IWindowNavigator
{
    private MainWindow? _main;
    private SceneWindow? _reader;
    private ExportWindow? _export;

    /// <summary>Attache les fenêtres une fois après leur création et avant toute navigation.</summary>
    public void Attach(MainWindow mainWindow, SceneWindow sceneWindow, ExportWindow exportWindow)
    {
        _main = mainWindow;
        _reader = sceneWindow;
        _export = exportWindow;
    }

    /// <inheritdoc/>
    public void OpenSceneReader(Guid sceneId, string title) => Reader.OpenScene(sceneId, title);

    /// <inheritdoc/>
    public void OpenSceneExport(Guid sceneId, string title) => Export.OpenScene(sceneId, title);

    /// <inheritdoc/>
    public void ToggleMainWindow() => Main.Toggle();

    /// <inheritdoc/>
    public void OpenMainWindow() => Main.IsOpen = true;

    /// <inheritdoc/>
    public void OpenSettings() => Main.OpenSettings();

    private MainWindow Main => _main
        ?? throw new InvalidOperationException("WindowNavigator.Attach doit être appelé avant toute navigation.");

    private SceneWindow Reader => _reader
        ?? throw new InvalidOperationException("WindowNavigator.Attach doit être appelé avant toute navigation.");

    private ExportWindow Export => _export
        ?? throw new InvalidOperationException("WindowNavigator.Attach doit être appelé avant toute navigation.");
}
