using Dalamud.Plugin.Services;
using System;

namespace SceneLog.Platform;

/// <summary>
/// <see cref="IMainThread"/> adossé à IFramework : chaque action postée est
/// exécutée au prochain tick du jeu (Framework.RunOnTick).
/// </summary>
public sealed class DalamudMainThread : IMainThread
{
    private readonly IFramework _framework;

    /// <summary>Initialise le fil du jeu.</summary>
    public DalamudMainThread(IFramework framework) => _framework = framework;

    /// <inheritdoc/>
    public void Post(Action action) => _framework.RunOnTick(action);
}
