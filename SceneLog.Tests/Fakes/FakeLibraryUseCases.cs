using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>Liste de scènes factice dont chaque appel est complété par le test.</summary>
public sealed class FakeListScenesUseCase : IListScenesUseCase
{
    private readonly List<TaskCompletionSource<SceneLibrary>> _tasks = new();

    /// <summary>Nombre d'appels reçus.</summary>
    public int Calls
    {
        get { lock (_tasks) return _tasks.Count; }
    }

    /// <inheritdoc/>
    public Task<SceneLibrary> ExecuteAsync()
    {
        lock (_tasks)
        {
            var tcs = new TaskCompletionSource<SceneLibrary>(TaskCreationOptions.RunContinuationsAsynchronously);
            _tasks.Add(tcs);
            return tcs.Task;
        }
    }

    /// <summary>Attend que <paramref name="count"/> appels aient été reçus.</summary>
    public async Task WaitForCallsAsync(int count)
    {
        for (var i = 0; i < 200 && Calls < count; i++)
            await Task.Delay(5);
        Calls.Should().BeGreaterThanOrEqualTo(count);
    }

    /// <summary>Complète un appel avec une bibliothèque.</summary>
    public void Complete(int callIndex, SceneLibrary library)
    {
        TaskCompletionSource<SceneLibrary> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetResult(library);
    }

    /// <summary>Fait échouer un appel.</summary>
    public void Fail(int callIndex, Exception exception)
    {
        TaskCompletionSource<SceneLibrary> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetException(exception);
    }
}

/// <summary>Liste de scènes interrompues factice et contrôlable.</summary>
public sealed class FakeListInterruptedScenesUseCase : IListInterruptedScenesUseCase
{
    private readonly List<TaskCompletionSource<IReadOnlyList<Scene>>> _tasks = new();

    /// <summary>Nombre d'appels reçus.</summary>
    public int Calls
    {
        get { lock (_tasks) return _tasks.Count; }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<Scene>> ExecuteAsync()
    {
        lock (_tasks)
        {
            var tcs = new TaskCompletionSource<IReadOnlyList<Scene>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _tasks.Add(tcs);
            return tcs.Task;
        }
    }

    /// <summary>Attend que <paramref name="count"/> appels aient été reçus.</summary>
    public async Task WaitForCallsAsync(int count)
    {
        for (var i = 0; i < 200 && Calls < count; i++)
            await Task.Delay(5);
        Calls.Should().BeGreaterThanOrEqualTo(count);
    }

    /// <summary>Complète un appel avec une liste.</summary>
    public void Complete(int callIndex, IReadOnlyList<Scene> scenes)
    {
        TaskCompletionSource<IReadOnlyList<Scene>> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetResult(scenes);
    }

    /// <summary>Fait échouer un appel.</summary>
    public void Fail(int callIndex, Exception exception)
    {
        TaskCompletionSource<IReadOnlyList<Scene>> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetException(exception);
    }
}
