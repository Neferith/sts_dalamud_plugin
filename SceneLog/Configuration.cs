using Dalamud.Configuration;
using System;

namespace SceneLog;

/// <summary>Configuration du plugin, persistée par Dalamud. Les données pures sont dans <see cref="SceneSettings"/>.</summary>
[Serializable]
public class Configuration : SceneSettings, IPluginConfiguration
{
    /// <summary>Version du schéma de configuration.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Enregistre la configuration via Dalamud.</summary>
    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
