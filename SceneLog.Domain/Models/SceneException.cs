using System;
using System.IO;

namespace SceneLog.Domain.Models;

/// <summary>
/// Base des refus liés à une scène. Le message est destiné au joueur, sans
/// identifiant ; <see cref="SceneId"/> est conservé pour le journal.
/// </summary>
public abstract class SceneException : InvalidOperationException
{
    private const string SceneIdDataKey = "SceneLog.SceneId";

    /// <summary>Initialise l'erreur avec son identifiant technique.</summary>
    protected SceneException(Guid sceneId, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        SceneId = sceneId;
    }

    /// <summary>Identifiant de la scène concernée, pour le journal uniquement.</summary>
    public Guid SceneId { get; }

    /// <summary>
    /// Associe un identifiant à une <see cref="InvalidDataException"/> scellée,
    /// sans changer son type : les catch existants continuent de la recevoir.
    /// </summary>
    public static InvalidDataException WithSceneId(InvalidDataException exception, Guid sceneId)
    {
        ArgumentNullException.ThrowIfNull(exception);
        exception.Data[SceneIdDataKey] = sceneId;
        return exception;
    }

    /// <summary>
    /// Lit l'identifiant porté par une <see cref="SceneException"/> ou par les
    /// <see cref="Exception.Data"/> d'une <see cref="InvalidDataException"/>.
    /// Retourne null si l'exception n'est pas liée à une scène identifiée.
    /// </summary>
    public static Guid? GetSceneId(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is SceneException sceneError)
            return sceneError.SceneId;
        return exception.Data[SceneIdDataKey] is Guid sceneId ? sceneId : null;
    }
}
