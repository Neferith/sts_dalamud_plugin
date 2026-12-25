using FluentAssertions;
using SceneLog.Domain.Reading;

namespace SceneLog.Tests.Fakes;

/// <summary>
/// Lecture de scène factice : chaque appel reste en attente jusqu'à Complete ou Fail,
/// pour contrôler les chargements, les rafraîchissements et les arrivées tardives.
/// </summary>
public sealed class FakeSceneReader : ISceneReader
{
    private readonly List<TaskCompletionSource<SceneReadResult>> _tasks = new();
    private readonly List<(Guid SceneId, long Offset)> _requests = new();

    /// <summary>Nombre d'appels reçus.</summary>
    public int Calls
    {
        get { lock (_tasks) return _tasks.Count; }
    }

    /// <summary>Requêtes reçues (scène et offset).</summary>
    public IReadOnlyList<(Guid SceneId, long Offset)> Requests
    {
        get { lock (_tasks) return _requests.ToArray(); }
    }

    /// <inheritdoc/>
    public Task<SceneReadResult> ReadAsync(Guid sceneId, long offset)
    {
        lock (_tasks)
        {
            var tcs = new TaskCompletionSource<SceneReadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _tasks.Add(tcs);
            _requests.Add((sceneId, offset));
            return tcs.Task;
        }
    }

    /// <summary>Attend que <paramref name="count"/> appels aient été reçus.</summary>
    public async Task WaitForCallsAsync(int count)
    {
        for (var i = 0; i < 200 && Calls < count; i++)
            await Task.Delay(5);
        Calls.Should().BeGreaterThanOrEqualTo(count, "le view model doit avoir lancé la lecture");
    }

    /// <summary>Complète l'appel d'index <paramref name="callIndex"/> avec un résultat.</summary>
    public void Complete(int callIndex, SceneReadResult result)
    {
        TaskCompletionSource<SceneReadResult> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetResult(result);
    }

    /// <summary>Fait échouer l'appel d'index <paramref name="callIndex"/>.</summary>
    public void Fail(int callIndex, Exception exception)
    {
        TaskCompletionSource<SceneReadResult> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetException(exception);
    }
}
