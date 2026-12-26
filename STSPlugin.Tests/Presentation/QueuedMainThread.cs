using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;

namespace STSPlugin.Tests.Presentation;

/// <summary>File d'actions que le test exécute lui-même, comme le fil du jeu.</summary>
internal sealed class QueuedMainThread
{
    private readonly ConcurrentQueue<Action> _actions = new();
    private readonly SemaphoreSlim _available = new(0);

    public void Run(Action action)
    {
        _actions.Enqueue(action);
        _available.Release();
    }

    public async Task RunNextAsync()
    {
        (await _available.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeTrue("une action est attendue");
        _actions.TryDequeue(out var action).Should().BeTrue();
        action!();
    }
}
