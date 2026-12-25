using SceneLog.ViewModels;
using System;

namespace SceneLog.Di;

/// <summary>
/// Factory des view models : UNIQUEMENT leur création. C'est la seule factory
/// qu'une fenêtre peut recevoir, et seulement si elle crée un view model par
/// scène (Lecture, Export). Chaque appel renvoie une NOUVELLE instance — pas de
/// singleton ici : un résultat en retard arrive dans l'ancien view model, qui
/// l'ignore.
/// </summary>
public interface IViewModelFactory
{
    /// <summary>Crée le view model d'export pour une scène.</summary>
    ExportViewModel MakeExportViewModel(Guid sceneId, string title);

    /// <summary>Crée le view model de lecture pour une scène.</summary>
    SceneViewModel MakeSceneViewModel(Guid sceneId, string title);
}
