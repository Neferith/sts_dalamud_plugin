using SceneLog.Domain.Models;
using SceneLog.Domain.Services;

namespace SceneLog.Tests.Fakes;

/// <summary>File d'écriture factice, avec flush contrôlable et trace d'ordre.</summary>
public sealed class FakeSceneWriteQueue : ISceneWriteQueue
{
    public List<string> Events { get; } = [];
    public List<Scene> EnqueuedScenes { get; } = [];
    public List<Guid> DeletedScenes { get; } = [];
    public string? LastError { get; set; }

    /// <summary>Si défini, le flush ne complète que quand ce TaskCompletionSource est résolu.</summary>
    public TaskCompletionSource? PendingFlush { get; set; }

    /// <summary>Trace partagée optionnelle pour vérifier l'ordre avec d'autres fakes.</summary>
    public List<string>? Trace { get; set; }

    /// <summary>Hook optionnel pour simuler des effets concurrents pendant un flush.</summary>
    public Action? OnFlush { get; set; }

    public void EnqueueScene(Scene scene)
    {
        Events.Add("Enqueue");
        Trace?.Add("Enqueue");
        EnqueuedScenes.Add(scene);
    }

    public Task FlushAsync()
    {
        Events.Add("Flush");
        Trace?.Add("Flush");
        OnFlush?.Invoke();
        return PendingFlush?.Task ?? Task.CompletedTask;
    }

    public Task DeleteSceneAsync(Guid sceneId)
    {
        Events.Add($"Delete:{sceneId}");
        Trace?.Add($"Delete:{sceneId}");
        DeletedScenes.Add(sceneId);
        return Task.CompletedTask;
    }
}
