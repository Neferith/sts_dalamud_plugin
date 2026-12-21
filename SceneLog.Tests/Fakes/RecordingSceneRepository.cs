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

    public async Task AppendEntriesAsync(Guid sceneId, IReadOnlyList<SceneEntry> entries)
    {
        var concurrent = Interlocked.Increment(ref _currentConcurrency);
        try
        {
            lock (Calls)
                MaxConcurrency = Math.Max(MaxConcurrency, concurrent);

            if (AppendDelay > TimeSpan.Zero)
                await Task.Delay(AppendDelay);

            lock (Calls)
            {
                Calls.Add($"Append:{sceneId}:{string.Join(",", entries.Select(e => e.Id))}");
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
        lock (Calls)
        {
            Calls.Add($"Save:{scene.Id}");
            Scenes[scene.Id] = scene;
        }
        return Task.CompletedTask;
    }

    public Task<SceneLibrary> ListScenesAsync()
    {
        lock (Calls)
            return Task.FromResult(new SceneLibrary(Scenes.Values.ToList(), []));
    }

    public Task<Scene?> LoadSceneAsync(Guid sceneId)
    {
        lock (Calls)
            return Task.FromResult(Scenes.TryGetValue(sceneId, out var scene) ? scene : null);
    }

    public Task<SceneEntriesResult> LoadEntriesAsync(Guid sceneId)
    {
        lock (Calls)
            return Task.FromResult(new SceneEntriesResult(
                Entries.TryGetValue(sceneId, out var entries) ? entries.ToList() : [], 0));
    }

    public Task DeleteSceneAsync(Guid sceneId)
    {
        lock (Calls)
        {
            Scenes.Remove(sceneId);
            Entries.Remove(sceneId);
        }
        return Task.CompletedTask;
    }
}
