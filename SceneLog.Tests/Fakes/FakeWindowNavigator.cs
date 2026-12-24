using SceneLog.Services;

namespace SceneLog.Tests.Fakes;

/// <summary>Navigateur de fenêtres factice : enregistre les ouvertures demandées.</summary>
public sealed class FakeWindowNavigator : IWindowNavigator
{
    /// <summary>Lectures ouvertes (scène, titre).</summary>
    public List<(Guid SceneId, string Title)> OpenedReaders { get; } = new();

    /// <summary>Exports ouverts (scène, titre).</summary>
    public List<(Guid SceneId, string Title)> OpenedExports { get; } = new();

    /// <summary>Nombre de bascules de la fenêtre principale.</summary>
    public int ToggleCount { get; private set; }

    /// <summary>Nombre d'ouvertures de la fenêtre principale.</summary>
    public int OpenCount { get; private set; }

    /// <summary>Nombre d'ouvertures des réglages.</summary>
    public int SettingsCount { get; private set; }

    /// <inheritdoc/>
    public void OpenSceneReader(Guid sceneId, string title) => OpenedReaders.Add((sceneId, title));

    /// <inheritdoc/>
    public void OpenSceneExport(Guid sceneId, string title) => OpenedExports.Add((sceneId, title));

    /// <inheritdoc/>
    public void ToggleMainWindow() => ToggleCount++;

    /// <inheritdoc/>
    public void OpenMainWindow() => OpenCount++;

    /// <inheritdoc/>
    public void OpenSettings() => SettingsCount++;
}
