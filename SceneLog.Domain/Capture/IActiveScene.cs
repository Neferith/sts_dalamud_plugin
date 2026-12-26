namespace SceneLog.Domain.Capture;

/// <summary>Accès minimal à la scène active, sans exposer le reste de l'enregistreur.</summary>
public interface IActiveScene
{
    /// <summary>Identifiant de la scène active, null si l'enregistreur est inactif.</summary>
    Guid? ActiveSceneId { get; }
}
