using Dalamud.Plugin.Services;
using System;

namespace SceneLog.Platform;

/// <summary>Journal Dalamud utilisant un gabarit « {0} » pour ne jamais interpréter les accolades du texte joueur.</summary>
public sealed class DalamudSceneLogLogger : ISceneLogLogger
{
    private readonly IPluginLog _log;

    /// <summary>Initialise le journal.</summary>
    public DalamudSceneLogLogger(IPluginLog log) => _log = log;

    /// <inheritdoc/>
    public void Warning(string message) => _log.Warning("{0}", message);

    /// <inheritdoc/>
    public void Error(Exception exception, string message) => _log.Error(exception, "{0}", message);
}
