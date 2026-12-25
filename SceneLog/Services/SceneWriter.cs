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

namespace SceneLog.Services;

/// <summary>
/// Écrit en arrière-plan les entrées et les métadonnées en attente. Une seule
/// écriture à la fois (sémaphore). Les entrées sont lues par <see cref="SceneRecorder.PeekPending"/>,
/// regroupées par scène de façon consécutive, écrites groupe par groupe, puis
/// retirées par <see cref="SceneRecorder.AcknowledgePending"/> juste après chaque
/// groupe réussi — jamais avant. Les entrées sont écrites avant les métadonnées :
/// en cas de crash entre les deux, le journal fait foi. Aucun type Dalamud.
/// </summary>
public sealed class SceneWriter : ISceneWriteQueue, IDisposable
{
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(3);
    private const string PlayerError = "Impossible d'écrire la scène sur le disque. Nouvel essai automatique.";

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

    /// <summary>Initialise le writer et démarre la boucle périodique.</summary>
    /// <param name="repository">Stockage des scènes.</param>
    /// <param name="recorder">Enregistreur dont la file d'écriture est puisée.</param>
    /// <param name="logger">Journal recevant le détail technique et l'identifiant.</param>
    /// <param name="flushInterval">Intervalle entre deux cycles (2 s par défaut).</param>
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
    /// <remarks>
    /// Le cycle est dispatché sur le pool de threads : aucune I/O ne s'exécute
    /// sur le fil de l'appelant (fil du jeu), même si le sémaphore est libre.
    /// </remarks>
    public Task FlushAsync() => Task.Run(RunCycleAsync);

    /// <inheritdoc/>
    /// <remarks>
    /// Dispatché sur le pool de threads comme <see cref="FlushAsync"/> : aucune I/O sur
    /// le fil de l'appelant. Les vérifications (scène active, entrées en attente) sont
    /// faites **dans le sémaphore** : l'état a pu changer entre l'appel et l'exécution.
    /// </remarks>
    public Task DeleteSceneAsync(Guid sceneId) => Task.Run(() => DeleteSceneCoreAsync(sceneId));

    private async Task DeleteSceneCoreAsync(Guid sceneId)
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_recorder.ActiveSceneId == sceneId)
                throw new SceneRefusedException(sceneId, "Cette scène est en cours : arrête-la avant de la supprimer.");

            if (_recorder.PeekPending().Any(p => p.SceneId == sceneId))
                throw new SceneRefusedException(sceneId, "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.");

            // Métadonnées en attente de cette scène : retirées, jamais écrites après suppression.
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
            // Arrêt de la boucle puis dernière écriture, 3 s maximum au total.
            var finish = Task.Run(async () =>
            {
                try { await _loop; }
                catch { /* boucle terminée */ }
                await RunCycleAsync();
            });

            if (finish.Wait(DisposeTimeout))
                _cts.Dispose();
        }
        catch
        {
            // Timeout ou erreur : on ne bloque pas au-delà du délai imparti.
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
            // Regroupement des entrées CONSÉCUTIVES par SceneId.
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
                // Les entrées restent en file : nouvel essai au cycle suivant.
                // On s'arrête ici : AcknowledgePending retire toujours les premières.
                ReportError(sceneId, ex);
                return false;
            }

            // Jamais d'Acknowledge avant l'écriture réussie.
            _recorder.AcknowledgePending(group.Count);

            // Si le groupe appartient à la scène courante, mettre en attente une copie
            // fraîche de ses métadonnées (EntryCount, Speakers à jour). Lecture de la
            // copie ET dépôt sous le même _lock que EnqueueScene : une version périmée
            // ne peut jamais remplacer une version Finished déposée entre-temps.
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
                    // Ne retirer que si la version en file est toujours celle écrite :
                    // une version plus récente envoyée pendant l'écriture reste en attente.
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
            // _lastError sert aussi d'état de panne : ne journaliser qu'au début.
            firstFailure = _lastError is null;
            _lastError = PlayerError;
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
