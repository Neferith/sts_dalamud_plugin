using System;

namespace STSPlugin.Presentation;

/// <summary>
/// Pause à respecter entre deux /random : le jeu ignore sans rien dire celui qui arrive trop tôt,
/// et le plugin attendrait une réponse qui ne viendra pas.
/// </summary>
/// <param name="timeProvider">Horloge utilisée pour mesurer la pause.</param>
public sealed class RandomCooldown(TimeProvider timeProvider)
{
    /// <summary>Durée de la pause. En jeu, 0,6 seconde ne suffit pas, une seconde oui.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(1);

    private DateTimeOffset? _lastRandomAt;

    /// <summary>Indique que le dernier /random est trop récent pour en lancer un autre.</summary>
    public bool IsActive => _lastRandomAt is { } last && timeProvider.GetUtcNow() - last < Delay;

    /// <summary>Repart pour une pause entière. À appeler à chaque /random envoyé, ou vu dans le chat.</summary>
    public void Restart() => _lastRandomAt = timeProvider.GetUtcNow();
}
