using System;

namespace SceneLog.Platform;

/// <summary>Fil du jeu sur lequel l'état des view models est modifié après un travail en arrière-plan.</summary>
public interface IMainThread
{
    /// <summary>Exécute l'action sur le fil du jeu, à une prochaine image.</summary>
    void Post(Action action);
}
