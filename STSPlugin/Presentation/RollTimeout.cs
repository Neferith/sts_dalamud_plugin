using System;

namespace STSPlugin.Presentation;

/// <summary>Type de jet dont le /random est attendu.</summary>
public enum RollTimeoutKind
{
    /// <summary>Jet initial.</summary>
    Roll,

    /// <summary>Relance des dés.</summary>
    Reroll,

    /// <summary>Dé à la place d'un jet raté.</summary>
    Replacement,
}

/// <summary>Mesure le délai de réponse à un /random et retient son expiration.</summary>
public sealed class RollTimeout
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(5);

    private readonly TimeProvider _timeProvider;
    private DateTimeOffset _startedAt;
    private RollTimeoutKind? _pendingKind;
    private RollTimeoutKind? _expiredKind;

    /// <summary>Initialise le délai avec l'horloge fournie.</summary>
    /// <param name="timeProvider">Horloge utilisée pour mesurer le délai.</param>
    public RollTimeout(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <summary>Indique qu'un /random est resté sans réponse.</summary>
    public bool HasNoResponse => _expiredKind.HasValue;

    /// <summary>Indique qu'un jet initial expiré interdit le reroll.</summary>
    public bool IsRerollBlocked => _expiredKind == RollTimeoutKind.Roll;

    /// <summary>Démarre le délai pour un jet ou un reroll.</summary>
    /// <param name="kind">Type de jet lancé.</param>
    public void Start(RollTimeoutKind kind)
    {
        _pendingKind = kind;
        _expiredKind = null;
        _startedAt = _timeProvider.GetUtcNow();
    }

    /// <summary>Repart pour un délai entier, si un jet est encore attendu.</summary>
    public void Restart() => _startedAt = _timeProvider.GetUtcNow();

    /// <summary>Vérifie si le délai est expiré.</summary>
    /// <returns>True une seule fois lorsque le délai expire, false sinon.</returns>
    public bool TryExpire()
    {
        if (_pendingKind is not { } kind || _timeProvider.GetUtcNow() - _startedAt < Delay)
            return false;

        _pendingKind = null;
        _expiredKind = kind;
        return true;
    }

    /// <summary>Arrête le délai lorsqu'un résultat est reçu.</summary>
    public void Complete()
    {
        _pendingKind = null;
        _expiredKind = null;
    }

    /// <summary>Réinitialise le délai et le blocage pour un nouvel event.</summary>
    public void Reset() => Complete();
}
