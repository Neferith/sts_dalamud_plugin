namespace SceneLog.Domain.Services;

/// <summary>État d'écriture en lecture seule, pour affichage.</summary>
public interface IWriteStatus
{
    /// <summary>Dernière erreur d'écriture rencontrée, null si le dernier cycle a réussi.</summary>
    string? LastError { get; }
}
