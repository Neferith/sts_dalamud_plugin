using Dalamud.Plugin.Services;
using System;

namespace SceneLog.Platform;

/// <summary>
/// <see cref="ISceneLogLogger"/> adossé à IPluginLog. Les messages passent par un
/// gabarit « {0} » : un texte contenant des accolades (titre de scène saisi par le
/// joueur) ne doit jamais être interprété comme un gabarit de format.
/// </summary>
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
