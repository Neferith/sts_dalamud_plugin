using Dalamud.Plugin.Services;
using System;

namespace SceneLog.Platform;

/// <summary>Exécute les actions au prochain tick du jeu via IFramework.</summary>
public sealed class DalamudMainThread : IMainThread
{
    private readonly IFramework _framework;

    /// <summary>Initialise le fil du jeu.</summary>
    public DalamudMainThread(IFramework framework) => _framework = framework;

    /// <inheritdoc/>
    public void Post(Action action) => _framework.RunOnTick(action);
}
