using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>
/// Modification de lecture factice et contrôlable. Complete applique l'action à la
/// scène fournie avant de la retourner, comme le use case réel.
/// </summary>
public sealed class FakeUpdateSceneReadingUseCase : IUpdateSceneReadingUseCase
{
    private readonly List<TaskCompletionSource<Scene>> _tasks = new();
    private readonly List<(Guid SceneId, Action<Scene> Update)> _requests = new();

    /// <summary>Nombre d'appels reçus.</summary>
    public int Calls
    {
        get { lock (_tasks) return _tasks.Count; }
    }

    /// <summary>Requêtes reçues (scène et action).</summary>
    public IReadOnlyList<(Guid SceneId, Action<Scene> Update)> Requests
    {
        get { lock (_tasks) return _requests.ToArray(); }
    }

    /// <inheritdoc/>
    public Task<Scene> ExecuteAsync(Guid sceneId, Action<Scene> update)
    {
        lock (_tasks)
        {
            var tcs = new TaskCompletionSource<Scene>(TaskCreationOptions.RunContinuationsAsynchronously);
            _tasks.Add(tcs);
            _requests.Add((sceneId, update));
            return tcs.Task;
        }
    }

    /// <summary>Attend que <paramref name="count"/> appels aient été reçus.</summary>
    public async Task WaitForCallsAsync(int count)
    {
        for (var i = 0; i < 200 && Calls < count; i++)
            await Task.Delay(5);
        Calls.Should().BeGreaterThanOrEqualTo(count, "le view model doit avoir lancé la modification");
    }

    /// <summary>Applique l'action à <paramref name="scene"/> et complète l'appel.</summary>
    public void Complete(int callIndex, Scene scene)
    {
        TaskCompletionSource<Scene> tcs;
        Action<Scene> update;
        lock (_tasks)
        {
            tcs = _tasks[callIndex];
            update = _requests[callIndex].Update;
        }
        update(scene);
        tcs.SetResult(scene);
    }

    /// <summary>Fait échouer l'appel d'index <paramref name="callIndex"/>.</summary>
    public void Fail(int callIndex, Exception exception)
    {
        TaskCompletionSource<Scene> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetException(exception);
    }
}
