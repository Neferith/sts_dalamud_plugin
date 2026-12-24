namespace SceneLog.Platform;

/// <summary>
/// Stockage des réglages, sans type Dalamud : les données pures
/// (<see cref="SceneSettings"/>) et leur persistance. Sépare la lecture des
/// réglages de leur sauvegarde Dalamud.
/// </summary>
public interface ISettingsStore
{
    /// <summary>Réglages courants (données pures).</summary>
    SceneSettings Settings { get; }

    /// <summary>Persiste les réglages.</summary>
    void Save();
}
