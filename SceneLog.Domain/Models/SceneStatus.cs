namespace SceneLog.Domain.Models;

/// <summary>État d'une scène.</summary>
public enum SceneStatus
{
    /// <summary>En cours d'enregistrement.</summary>
    Recording,
    /// <summary>En pause.</summary>
    Paused,
    /// <summary>Terminée.</summary>
    Finished,
}
