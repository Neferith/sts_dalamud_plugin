using System;

namespace SceneLog.Platform;

/// <summary>
/// Journal du plugin, sans type Dalamud. Règle absolue : JAMAIS le texte des
/// messages de joueurs dans les logs — uniquement des motifs d'erreur et des
/// identifiants techniques.
/// </summary>
public interface ISceneLogLogger
{
    /// <summary>Journalise un avertissement.</summary>
    void Warning(string message);

    /// <summary>Journalise une erreur avec son exception.</summary>
    void Error(Exception exception, string message);
}
