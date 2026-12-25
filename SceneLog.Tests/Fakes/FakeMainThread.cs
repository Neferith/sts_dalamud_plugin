using FluentAssertions;
using SceneLog.Platform;
using System.Collections.Concurrent;

namespace SceneLog.Tests.Fakes;

/// <summary>Fil du jeu factice, avec file concurrente et exécution différée via Pump.</summary>
public sealed class FakeMainThread : IMainThread
{
    private readonly ConcurrentQueue<Action> _pending = new();

    /// <summary>Nombre d'actions en attente.</summary>
    public int PendingCount => _pending.Count;

    /// <inheritdoc/>
    public void Post(Action action) => _pending.Enqueue(action);

    /// <summary>Attend toutes les continuations avant <see cref="Pump"/> : une seule action postée ne garantit pas les autres.</summary>
    public async Task WaitForPostsAsync(int expectedCount)
    {
        for (var i = 0; i < 200 && _pending.Count < expectedCount; i++)
            await Task.Delay(5);

        _pending.Count.Should().BeGreaterThanOrEqualTo(expectedCount,
            "toutes les continuations doivent être postées avant de pomper : " +
            "une action isolée ne garantit pas que les autres sont arrivées du pool de threads");
    }

    /// <summary>Exécute une seule action, sans pomper les continuations qu'elle déclenche.</summary>
    public bool PumpSingle()
    {
        if (!_pending.TryDequeue(out var action))
            return false;
        action();
        return true;
    }

    /// <summary>Exécute toutes les actions en attente, dans l'ordre.</summary>
    public void Pump()
    {
        while (_pending.TryDequeue(out var action))
            action();
    }
}
