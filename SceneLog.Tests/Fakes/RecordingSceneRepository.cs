using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;

namespace SceneLog.Tests.Fakes;

/// <summary>
/// Repository en mémoire qui enregistre ses appels, suit la concurrence maximale
/// et peut ralentir les ajouts. Sert à vérifier l'ordre et le regroupement des écritures.
/// </summary>
public sealed class RecordingSceneRepository : ISceneRepository
{
    private int _currentConcurrency;

    public List<string> Calls { get; } = [];
    public Dictionary<Guid, List<SceneEntry>> Entries { get; } = new();
    public Dictionary<Guid, Scene> Scenes { get; } = new();
    public int MaxConcurrency { get; private set; }
    public TimeSpan AppendDelay { get; set; } = TimeSpan.Zero;

    /// <summary>Échec facultatif des ajouts d'entrées.</summary>
    public Exception? AppendFailure { get; set; }

    /// <summary>Échec facultatif des écritures de métadonnées.</summary>
    public Exception? SaveFailure { get; set; }

    /// <summary>Trace partagée optionnelle pour vérifier l'ordre avec d'autres fakes.</summary>
    public List<string>? Trace { get; set; }

    private void Record(string call)
    {
        Calls.Add(call);
        Trace?.Add(call);
    }

    public async Task AppendEntriesAsync(Guid sceneId, IReadOnlyList<SceneEntry> entries)
    {
        var concurrent = Interlocked.Increment(ref _currentConcurrency);
        try
        {
            lock (Calls)
                MaxConcurrency = Math.Max(MaxConcurrency, concurrent);

            if (AppendDelay > TimeSpan.Zero)
                await Task.Delay(AppendDelay);
            if (AppendFailure is not null)
                throw AppendFailure;

            lock (Calls)
            {
                Record($"Append:{sceneId}:{string.Join(",", entries.Select(e => e.Id))}");
                if (!Entries.TryGetValue(sceneId, out var list))
                    Entries[sceneId] = list = [];
                list.AddRange(entries);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _currentConcurrency);
        }
    }

    public Task SaveSceneAsync(Scene scene)
    {
        if (SaveFailure is not null)
            return Task.FromException(SaveFailure);

        lock (Calls)
        {
            Record($"Save:{scene.Id}");
            Scenes[scene.Id] = scene;
        }
        return Task.CompletedTask;
    }

    public Task<SceneLibrary> ListScenesAsync()
    {
        lock (Calls)
        {
            Record("ListScenes");
            return Task.FromResult(new SceneLibrary(Scenes.Values.ToList(), []));
        }
    }

    public Task<Scene?> LoadSceneAsync(Guid sceneId)
    {
        lock (Calls)
        {
            Record($"LoadScene:{sceneId}");
            return Task.FromResult(Scenes.TryGetValue(sceneId, out var scene) ? scene : null);
        }
    }

    public Task<SceneEntriesResult> LoadEntriesAsync(Guid sceneId)
    {
        lock (Calls)
        {
            Record($"LoadEntries:{sceneId}");
            return Task.FromResult(new SceneEntriesResult(
                Entries.TryGetValue(sceneId, out var entries) ? entries.ToList() : [], 0));
        }
    }

    /// <summary>Fake : l'offset est interprété comme un INDEX dans la liste (simplification).</summary>
    public Task<SceneEntriesPage> LoadEntriesPageAsync(Guid sceneId, long offset)
    {
        lock (Calls)
        {
            Record($"LoadPage:{sceneId}");
            var entries = Entries.TryGetValue(sceneId, out var list) ? list : [];
            var page = entries.Skip((int)offset).ToList();
            return Task.FromResult(new SceneEntriesPage(page, 0, entries.Count));
        }
    }

    public Task DeleteSceneAsync(Guid sceneId)
    {
        lock (Calls)
        {
            Record($"Delete:{sceneId}");
            Scenes.Remove(sceneId);
            Entries.Remove(sceneId);
        }
        return Task.CompletedTask;
    }
}
