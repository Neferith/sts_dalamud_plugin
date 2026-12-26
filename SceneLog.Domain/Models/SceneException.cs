using System;
using System.IO;

namespace SceneLog.Domain.Models;

/// <summary>
/// Base des refus liés à une scène. Le message destiné au joueur ne contient pas
/// l'identifiant, conservé pour le journal.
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
    /// Associe un identifiant à une <see cref="InvalidDataException"/> sans changer son type.
    /// Les catch existants continuent donc de la recevoir.
    /// </summary>
    public static InvalidDataException WithSceneId(InvalidDataException exception, Guid sceneId)
    {
        ArgumentNullException.ThrowIfNull(exception);
        exception.Data[SceneIdDataKey] = sceneId;
        return exception;
    }

    /// <summary>
    /// Lit l'identifiant porté par une <see cref="SceneException"/> ou les <see cref="Exception.Data"/>
    /// d'une <see cref="InvalidDataException"/>. Null si aucune scène identifiée n'est liée.
    /// </summary>
    public static Guid? GetSceneId(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is SceneException sceneError)
            return sceneError.SceneId;
        return exception.Data[SceneIdDataKey] is Guid sceneId ? sceneId : null;
    }
}
