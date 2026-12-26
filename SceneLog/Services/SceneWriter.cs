using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.Services;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Resources;

namespace SceneLog.Services;

/// <summary>Écrit en arrière-plan les entrées puis les métadonnées, avec une seule écriture à la fois.</summary>
/// <remarks>Les entrées ne sont acquittées qu'après succès. Elles précèdent les métadonnées afin que le journal fasse foi après un crash.</remarks>
public sealed class SceneWriter : ISceneWriteQueue, IDisposable
{
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(3);

    private readonly ISceneRepository _repository;
    private readonly SceneRecorder _recorder;
    private readonly ISceneLogLogger _logger;
    private readonly TimeSpan _interval;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private readonly object _lock = new();
    private readonly Dictionary<Guid, Scene> _pendingScenes = new();
    private string? _lastError;

    /// <summary>Initialise le writer et démarre sa boucle périodique.</summary>
    public SceneWriter(
        ISceneRepository repository,
        SceneRecorder recorder,
        ISceneLogLogger logger,
        TimeSpan? flushInterval = null)
    {
        _repository = repository;
        _recorder = recorder;
        _logger = logger;
        _interval = flushInterval ?? DefaultInterval;
        _loop = Task.Run(() => LoopAsync(_cts.Token));
    }

    /// <inheritdoc/>
    public string? LastError
    {
        get { lock (_lock) return _lastError; }
    }

    /// <inheritdoc/>
    public void EnqueueScene(Scene scene)
    {
        lock (_lock)
        {
            _pendingScenes[scene.Id] = scene;
        }
    }

    /// <inheritdoc/>
    /// <summary>Exécute un cycle sur le pool de threads, sans I/O sur le fil appelant.</summary>
    public Task FlushAsync() => Task.Run(RunCycleAsync);

    /// <inheritdoc/>
    /// <summary>Supprime sur le pool de threads et revérifie l'état dans le sémaphore, car il a pu changer depuis l'appel.</summary>
    public Task DeleteSceneAsync(Guid sceneId) => Task.Run(() => DeleteSceneCoreAsync(sceneId));

    private async Task DeleteSceneCoreAsync(Guid sceneId)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_recorder.ActiveSceneId == sceneId)
                throw new SceneRefusedException(sceneId, Strings.SceneDeleteActiveError);

            if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
                throw new SceneRefusedException(sceneId, Strings.SceneDeletePendingError);

            // Ne jamais écrire les métadonnées en attente après la suppression.
            lock (_lock)
            {
                _pendingScenes.Remove(sceneId);
            }

            await _repository.DeleteSceneAsync(sceneId);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _cts.Cancel();
        try
        {
            // Arrêter la boucle puis effectuer une dernière écriture, dans la limite de 3 s.
            var finish = Task.Run(async () =>
            {
                try { await _loop; }
                catch { }
                await RunCycleAsync();
            });

            if (finish.Wait(DisposeTimeout))
                _cts.Dispose();
        }
        catch
        {
            // Ne pas bloquer au-delà du délai imparti.
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_interval, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await RunCycleAsync();
        }
    }

    private async Task RunCycleAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            var entriesOk = await WritePendingEntriesAsync();
            var scenesOk = await WritePendingScenesAsync();
            if (entriesOk && scenesOk)
                ClearError();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task<bool> WritePendingEntriesAsync()
    {
        var pending = _recorder.PeekPending();
        var index = 0;

        while (index < pending.Count)
        {
            var sceneId = pending[index].SceneId;
            var group = new List<SceneEntry>();
            while (index < pending.Count && pending[index].SceneId == sceneId)
            {
                group.Add(pending[index].Entry);
                index++;
            }

            try
            {
                await _repository.AppendEntriesAsync(sceneId, group);
            }
            catch (Exception ex)
            {
                // Conserver les entrées en file pour un nouvel essai, car AcknowledgePending retire les premières.
                ReportError(sceneId, ex);
                return false;
            }

            // Ne retirer les entrées qu'après une écriture réussie.
            _recorder.AcknowledgePending(group.Count);

            // Lire et déposer la copie sous le même verrou qu'EnqueueScene pour ne jamais écraser une version plus récente.
            lock (_lock)
            {
                var current = _recorder.CurrentScene;
                if (current is not null && current.Id == sceneId)
                    _pendingScenes[sceneId] = current;
            }
        }

        return true;
    }

    private async Task<bool> WritePendingScenesAsync()
    {
        List<KeyValuePair<Guid, Scene>> snapshot;
        lock (_lock)
        {
            snapshot = _pendingScenes.ToList();
        }

        var ok = true;
        foreach (var (sceneId, scene) in snapshot)
        {
            try
            {
                await _repository.SaveSceneAsync(scene);
                lock (_lock)
                {
                    // Une version plus récente envoyée pendant l'écriture doit rester en attente.
                    if (_pendingScenes.TryGetValue(sceneId, out var current) && ReferenceEquals(current, scene))
                        _pendingScenes.Remove(sceneId);
                }
            }
            catch (Exception ex)
            {
                ReportError(sceneId, ex);
                ok = false;
            }
        }

        return ok;
    }

    private void ReportError(Guid sceneId, Exception exception)
    {
        bool firstFailure;
        lock (_lock)
        {
            // _lastError sert aussi d'état de panne : ne journaliser qu'au premier échec.
            firstFailure = _lastError is null;
            _lastError = Strings.SceneWriteRetryError;
        }

        if (firstFailure)
            _logger.Error(exception, $"[SceneLog] Échec d'écriture de la scène {sceneId}. Nouvel essai automatique.");
    }

    private void ClearError()
    {
        lock (_lock)
        {
            _lastError = null;
        }
    }
}
