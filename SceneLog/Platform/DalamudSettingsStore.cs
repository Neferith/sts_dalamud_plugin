using Dalamud.Plugin;

namespace SceneLog.Platform;

/// <summary>
/// <see cref="ISettingsStore"/> adossé à la Configuration persistée par Dalamud.
/// Passe par IDalamudPluginInterface directement — pas par le statique Plugin —
/// pour que le service n'ait aucune dépendance cachée.
/// </summary>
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
