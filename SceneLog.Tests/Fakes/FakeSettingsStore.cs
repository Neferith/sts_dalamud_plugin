using SceneLog.Platform;

namespace SceneLog.Tests.Fakes;

/// <summary>Stockage de réglages factice : SceneSettings réel + compteur de sauvegardes.</summary>
public sealed class FakeSettingsStore : ISettingsStore
{
    /// <summary>Initialise le stockage avec les réglages donnés.</summary>
    public FakeSettingsStore(SceneSettings settings) => Settings = settings;

    /// <inheritdoc/>
    public SceneSettings Settings { get; }

    /// <summary>Nombre d'appels à <see cref="Save"/>.</summary>
    public int SaveCount { get; private set; }

    /// <inheritdoc/>
    public void Save() => SaveCount++;
}
