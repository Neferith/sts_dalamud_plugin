using SceneLog.Domain.Models;

namespace SceneLog.Domain.Capture;

/// <summary>
/// État de l'enregistrement en lecture seule, sans exposer les commandes de
/// l'enregistreur aux view models. Les propriétés sont lues sur le fil du jeu.
/// </summary>
public interface IRecordingStatus : IActiveScene
{
    /// <summary>État courant de l'enregistreur.</summary>
    RecorderState State { get; }

    /// <summary>Copie de la scène courante ou de la dernière scène terminée.</summary>
    Scene? CurrentScene { get; }

    /// <summary>Nombre de messages actuellement dans le tampon.</summary>
    int BufferedCount { get; }

    /// <summary>Scènes distinctes ayant des entrées en attente d'écriture.</summary>
    IReadOnlySet<Guid> PendingSceneIds { get; }

    /// <summary>Personnes ayant parlé récemment dans le tampon.</summary>
    IReadOnlyList<Speaker> RecentBufferSpeakers { get; }

    /// <summary>Personnes ayant parlé hors sélection pendant la scène active.</summary>
    IReadOnlyList<Speaker> OutOfSelectionSpeakers { get; }
}
