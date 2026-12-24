using System;

namespace SceneLog.Platform;

/// <summary>
/// Fil du jeu, sans type Dalamud : les view models et services l'utilisent pour
/// revenir sur le fil du jeu après un travail en arrière-plan. L'état d'un view
/// model n'est modifié que sur ce fil.
/// </summary>
public interface IMainThread
{
    /// <summary>Exécute l'action sur le fil du jeu, à une prochaine image.</summary>
    void Post(Action action);
}
