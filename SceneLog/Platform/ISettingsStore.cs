namespace SceneLog.Platform;

/// <summary>Lit les réglages purs et sépare leur sauvegarde Dalamud.</summary>
public interface ISettingsStore
{
    /// <summary>Réglages courants (données pures).</summary>
    SceneSettings Settings { get; }

    /// <summary>Persiste les réglages.</summary>
    void Save();
}
