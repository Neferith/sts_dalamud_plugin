using System;

namespace SceneLog.Services;

/// <summary>
/// Navigation entre les fenêtres, sans connaître leur implémentation : ouvrir la
/// lecture, ouvrir l'export, ouvrir ou basculer la fenêtre principale, ouvrir les
/// réglages. Les commandes et les services passent par cette interface plutôt que
/// de connaître les fenêtres.
/// </summary>
public interface IWindowNavigator
{
    /// <summary>Ouvre la vue lecture sur une scène.</summary>
    void OpenSceneReader(Guid sceneId, string title);

    /// <summary>Ouvre la fenêtre d'export sur une scène (état du moment).</summary>
    void OpenSceneExport(Guid sceneId, string title);

    /// <summary>Bascule la fenêtre principale (ouverte → fermée, et inversement).</summary>
    void ToggleMainWindow();

    /// <summary>Ouvre la fenêtre principale sans la refermer si elle est déjà ouverte.</summary>
    void OpenMainWindow();

    /// <summary>Ouvre la fenêtre principale sur l'onglet Réglages.</summary>
    void OpenSettings();
}
