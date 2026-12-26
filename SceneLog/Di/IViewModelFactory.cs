using SceneLog.ViewModels;
using System;

namespace SceneLog.Di;

/// <summary>Crée un nouveau view model par scène ouverte ; une instance libérée ignore ainsi les résultats tardifs.</summary>
public interface IViewModelFactory
{
    /// <summary>Crée le view model d'export pour une scène.</summary>
    ExportViewModel MakeExportViewModel(Guid sceneId, string title);

    /// <summary>Crée le view model de lecture pour une scène.</summary>
    SceneViewModel MakeSceneViewModel(Guid sceneId, string title);
}
