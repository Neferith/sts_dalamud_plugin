using Dalamud.Plugin;

namespace SceneLog.Platform;

/// <summary>Persiste la configuration via IDalamudPluginInterface, sans dépendance au plugin statique.</summary>
public sealed class DalamudSettingsStore : ISettingsStore
{
    private readonly Configuration _configuration;
    private readonly IDalamudPluginInterface _pluginInterface;

    /// <summary>Initialise le stockage.</summary>
    public DalamudSettingsStore(Configuration configuration, IDalamudPluginInterface pluginInterface)
    {
        _configuration = configuration;
        _pluginInterface = pluginInterface;
    }

    /// <inheritdoc/>
    public SceneSettings Settings => _configuration;

    /// <inheritdoc/>
    public void Save() => _pluginInterface.SavePluginConfig(_configuration);
}
