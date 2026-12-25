using FluentAssertions;
using SceneLog.Platform;
using System.Collections.Concurrent;

namespace SceneLog.Tests.Fakes;

/// <summary>
/// Fil du jeu factice : les actions postées sont mises en file et ne s'exécutent
/// que lorsque le test appelle <see cref="Pump"/> — comme Framework.RunOnTick,
/// qui diffère l'exécution à l'image suivante. File CONCURRENTE : les
/// continuations de tâches arrivent du pool de threads, potentiellement en
/// même temps que le test lit la file.
/// </summary>
public sealed class FakeMainThread : IMainThread
{
    private readonly ConcurrentQueue<Action> _pending = new();

    /// <summary>Nombre d'actions en attente.</summary>
    public int PendingCount => _pending.Count;

    /// <inheritdoc/>
    public void Post(Action action) => _pending.Enqueue(action);

    /// <summary>
    /// Attend que <paramref name="expectedCount"/> actions aient été postées,
    /// puis échoue clairement si ce n'est pas le cas. À utiliser AVANT
    /// <see cref="Pump"/> quand plusieurs opérations sont lancées : les
    /// continuations arrivent du pool de threads, une seule action postée ne
    /// garantit pas que les autres sont arrivées.
    /// </summary>
    public async Task WaitForPostsAsync(int expectedCount)
    {
        for (var i = 0; i < 200 && _pending.Count < expectedCount; i++)
            await Task.Delay(5);

        _pending.Count.Should().BeGreaterThanOrEqualTo(expectedCount,
            "toutes les continuations doivent être postées avant de pomper : " +
            "une action isolée ne garantit pas que les autres sont arrivées du pool de threads");
    }

    /// <summary>Exécute une seule action en attente, dans l'ordre. Utile quand l'action
    /// lance elle-même un travail dont la continuation ne doit pas être pompée tout de suite.</summary>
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
