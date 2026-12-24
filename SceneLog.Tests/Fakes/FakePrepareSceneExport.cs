using FluentAssertions;
using SceneLog.Domain.Export;

namespace SceneLog.Tests.Fakes;

/// <summary>
/// Préparation d'export factice : chaque appel est enregistré et retourne une tâche
/// que le test complète QUAND il veut (Complete/Fail par index d'appel) — pour
/// éprouver les résultats périmés et les arrivées tardives. Appels thread-safe :
/// ExecuteAsync tourne sur le pool de threads (Task.Run du view model).
/// </summary>
public sealed class FakePrepareSceneExport : IPrepareSceneExportUseCase
{
    private readonly List<TaskCompletionSource<PreparedSceneExport?>> _tasks = new();
    private readonly List<(Guid SceneId, ExportFormat Format, ExportOptions Options)> _requests = new();

    /// <summary>Nombre d'appels reçus.</summary>
    public int Calls
    {
        get { lock (_tasks) return _tasks.Count; }
    }

    /// <summary>Requêtes reçues (scène, format, options).</summary>
    public IReadOnlyList<(Guid SceneId, ExportFormat Format, ExportOptions Options)> Requests
    {
        get { lock (_tasks) return _requests.ToArray(); }
    }

    /// <inheritdoc/>
    public Task<PreparedSceneExport?> ExecuteAsync(Guid sceneId, ExportFormat format, ExportOptions options)
    {
        lock (_tasks)
        {
            var tcs = new TaskCompletionSource<PreparedSceneExport?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _tasks.Add(tcs);
            _requests.Add((sceneId, format, options));
            return tcs.Task;
        }
    }

    /// <summary>Attend que <paramref name="count"/> appels aient été reçus.</summary>
    public async Task WaitForCallsAsync(int count)
    {
        for (var i = 0; i < 200 && Calls < count; i++)
            await Task.Delay(5);
        Calls.Should().BeGreaterThanOrEqualTo(count, "le view model doit avoir lancé la génération");
    }

    /// <summary>Complète l'appel d'index <paramref name="callIndex"/> avec un résultat.</summary>
    public void Complete(int callIndex, PreparedSceneExport? result)
    {
        TaskCompletionSource<PreparedSceneExport?> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetResult(result);
    }

    /// <summary>Fait échouer l'appel d'index <paramref name="callIndex"/>.</summary>
    public void Fail(int callIndex, Exception exception)
    {
        TaskCompletionSource<PreparedSceneExport?> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetException(exception);
    }
}
