using System;

namespace SceneLog.Platform;

/// <summary>Journal sans type Dalamud, limité aux erreurs et identifiants techniques : jamais le texte des messages de joueurs.</summary>
public interface ISceneLogLogger
{
    /// <summary>Journalise un avertissement.</summary>
    void Warning(string message);

    /// <summary>Journalise une erreur avec son exception.</summary>
    void Error(Exception exception, string message);
}
