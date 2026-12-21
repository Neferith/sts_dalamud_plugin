namespace SceneLog.Domain.Capture;

/// <summary>État de l'enregistreur de scènes.</summary>
public enum RecorderState
{
    /// <summary>Aucune scène en cours ; les messages vont dans le tampon si celui-ci est actif.</summary>
    Idle,
    /// <summary>Enregistrement en cours : les messages reçoivent un Id et rejoignent la file d'écriture.</summary>
    Recording,
    /// <summary>En pause : les messages sont ignorés, y compris par le tampon.</summary>
    Paused,
}
