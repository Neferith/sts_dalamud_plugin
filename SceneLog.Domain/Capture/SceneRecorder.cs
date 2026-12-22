using SceneLog.Domain.Models;

namespace SceneLog.Domain.Capture;

/// <summary>
/// Enregistre les messages capturés dans une scène. Sans I/O : les entrées
/// prêtes à être persistées sont lues via <see cref="PeekPending"/> puis
/// retirées par <see cref="AcknowledgePending"/> après écriture réussie.
/// Tous les accès sont protégés par un seul verrou, sans I/O à l'intérieur.
/// </summary>
public sealed class SceneRecorder
{
    private readonly TimeProvider _timeProvider;
    private readonly int _maxBufferEntries;
    private readonly object _lock = new();

    private readonly List<SceneEntry> _buffer = [];
    private readonly List<PendingEntry> _pending = [];
    private RecorderState _state = RecorderState.Idle;
    private Scene? _currentScene;
    private int _nextId = 1;
    private int _bufferMinutes;

    /// <summary>Initialise l'enregistreur.</summary>
    /// <param name="timeProvider">Horloge utilisée pour l'heure courante (tests).</param>
    /// <param name="bufferMinutes">Durée du tampon en minutes (0 = désactivé, 60 max).</param>
    /// <param name="maxBufferEntries">Nombre maximum d'entrées dans le tampon.</param>
    public SceneRecorder(TimeProvider timeProvider, int bufferMinutes = 10, int maxBufferEntries = 2000)
    {
        if (bufferMinutes is < 0 or > 60)
            throw new ArgumentOutOfRangeException(nameof(bufferMinutes), "Le tampon doit être entre 0 et 60 minutes.");
        if (maxBufferEntries <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxBufferEntries), "Le tampon doit pouvoir contenir au moins une entrée.");

        _timeProvider = timeProvider;
        _bufferMinutes = bufferMinutes;
        _maxBufferEntries = maxBufferEntries;
    }

    /// <summary>État courant de l'enregistreur.</summary>
    public RecorderState State
    {
        get { lock (_lock) return _state; }
    }

    /// <summary>
    /// Copie profonde de la scène en cours (ou de la dernière scène terminée),
    /// faite sous le verrou. Modifier la copie ne change pas la scène interne :
    /// utiliser <see cref="UpdateCurrentScene"/> pour cela. Null si aucune scène.
    /// </summary>
    public Scene? CurrentScene
    {
        get { lock (_lock) return _currentScene is null ? null : CopyScene(_currentScene); }
    }

    /// <summary>Id de la scène active (Recording ou Paused), null si l'enregistreur est idle.</summary>
    public Guid? ActiveSceneId
    {
        get { lock (_lock) return _state == RecorderState.Idle ? null : _currentScene?.Id; }
    }

    /// <summary>Nombre d'entrées actuellement dans le tampon.</summary>
    public int BufferedCount
    {
        get { lock (_lock) return _buffer.Count; }
    }

    /// <summary>Nombre d'entrées en attente d'écriture.</summary>
    public int PendingCount
    {
        get { lock (_lock) return _pending.Count; }
    }

    /// <summary>
    /// Traite un message capturé, horodaté à l'heure courante.
    /// Le texte est nettoyé ; un texte vide après nettoyage n'est pas enregistré.
    /// </summary>
    public void Capture(SceneChannel channel, int? channelIndex, Speaker? speaker, string text)
        => Capture(channel, channelIndex, speaker, text, _timeProvider.GetUtcNow());

    /// <summary>
    /// Traite un message capturé à une heure donnée. En <see cref="RecorderState.Idle"/>,
    /// le message rejoint le tampon (si actif) ; en <see cref="RecorderState.Recording"/>,
    /// il reçoit un Id et rejoint la file d'écriture ; en pause, il est ignoré.
    /// </summary>
    public void Capture(SceneChannel channel, int? channelIndex, Speaker? speaker, string text, DateTimeOffset at)
    {
        lock (_lock)
        {
            if (_state == RecorderState.Paused)
                return;

            var sanitized = TextSanitizer.Sanitize(text);
            if (sanitized.Length == 0)
                return;

            if (_state == RecorderState.Recording)
            {
                var entry = new SceneEntry(_nextId++, at, channel, channelIndex, speaker, sanitized);
                _pending.Add(new PendingEntry(_currentScene!.Id, entry));
                _currentScene.EntryCount++;
                RegisterSpeaker(speaker);
                return;
            }

            // Idle : tampon, si actif.
            if (_bufferMinutes == 0)
                return;

            PurgeExpiredBuffer(at);
            _buffer.Add(new SceneEntry(0, at, channel, channelIndex, speaker, sanitized));
            if (_buffer.Count > _maxBufferEntries)
                _buffer.RemoveRange(0, _buffer.Count - _maxBufferEntries);
        }
    }

    /// <summary>Démarre une nouvelle scène. Le tampon est vidé dans tous les cas ;
    /// la file d'écriture, elle, n'est jamais vidée.</summary>
    /// <param name="title">Titre de la scène.</param>
    /// <param name="place">Lieu de la scène.</param>
    /// <param name="includeRecentBuffer">
    /// Si true, le contenu du tampon devient le début de la scène et
    /// <see cref="Scene.StartedAt"/> prend l'heure de la première entrée.
    /// </param>
    public void Start(string title, string place, bool includeRecentBuffer)
    {
        lock (_lock)
        {
            if (_state != RecorderState.Idle)
                throw new InvalidOperationException("Une scène est déjà en cours.");

            PurgeExpiredBuffer(_timeProvider.GetUtcNow());

            var scene = new Scene
            {
                Id = Guid.NewGuid(),
                Title = title,
                Place = place,
                Status = SceneStatus.Recording,
                StartedAt = _timeProvider.GetUtcNow(),
            };

            _currentScene = scene;
            _nextId = 1;

            if (includeRecentBuffer && _buffer.Count > 0)
            {
                scene.StartedAt = _buffer[0].At;
                foreach (var buffered in _buffer)
                {
                    var promoted = buffered with { Id = _nextId++ };
                    _pending.Add(new PendingEntry(scene.Id, promoted));
                    RegisterSpeaker(promoted.Speaker);
                }
                scene.EntryCount = _buffer.Count;
            }

            _buffer.Clear();
            _state = RecorderState.Recording;
        }
    }

    /// <summary>Met la scène en pause. Les messages sont alors ignorés.</summary>
    public void Pause()
    {
        lock (_lock)
        {
            if (_state != RecorderState.Recording)
                throw new InvalidOperationException("Seule une scène en cours d'enregistrement peut être mise en pause.");

            _state = RecorderState.Paused;
            _currentScene!.Status = SceneStatus.Paused;
        }
    }

    /// <summary>Reprend une scène en pause.</summary>
    public void Resume()
    {
        lock (_lock)
        {
            if (_state != RecorderState.Paused)
                throw new InvalidOperationException("Seule une scène en pause peut être reprise.");

            _state = RecorderState.Recording;
            _currentScene!.Status = SceneStatus.Recording;
        }
    }

    /// <summary>Termine la scène en cours et repasse à l'état idle.</summary>
    public void Stop()
    {
        lock (_lock)
        {
            if (_state == RecorderState.Idle)
                throw new InvalidOperationException("Aucune scène en cours.");

            _currentScene!.Status = SceneStatus.Finished;
            _currentScene.EndedAt = _timeProvider.GetUtcNow();
            _state = RecorderState.Idle;
        }
    }

    /// <summary>
    /// Reprend une scène interrompue (après un crash) à partir de son contenu relu.
    /// Le prochain Id est le maximum existant + 1 ; EntryCount et Speakers sont recalculés.
    /// La scène reçue est copiée avant modification : l'objet passé n'est ni modifié
    /// ni conservé. La file d'écriture n'est pas vidée.
    /// </summary>
    /// <param name="scene">Métadonnées de la scène relues depuis le disque.</param>
    /// <param name="existingEntries">Entrées déjà persistées de la scène.</param>
    public void ResumeInterrupted(Scene scene, IReadOnlyList<SceneEntry> existingEntries)
    {
        lock (_lock)
        {
            if (_state != RecorderState.Idle)
                throw new InvalidOperationException("Une scène est déjà en cours.");

            _buffer.Clear();

            var copy = CopyScene(scene);
            copy.Status = SceneStatus.Recording;
            copy.EntryCount = existingEntries.Count;
            copy.Speakers = SceneSpeakers.FromEntries(existingEntries);

            _currentScene = copy;
            _nextId = existingEntries.Count == 0 ? 1 : existingEntries.Max(e => e.Id) + 1;
            _state = RecorderState.Recording;
        }
    }

    /// <summary>
    /// Applique une modification à la scène interne, sous le verrou
    /// (titre, lieu, réglages…). Exception si aucune scène n'existe.
    /// </summary>
    /// <param name="update">Action de modification appliquée à la scène interne.</param>
    public void UpdateCurrentScene(Action<Scene> update)
    {
        lock (_lock)
        {
            if (_currentScene is null)
                throw new InvalidOperationException("Aucune scène en cours.");

            update(_currentScene);
        }
    }

    /// <summary>
    /// Change la durée du tampon (mêmes bornes que le constructeur) et purge
    /// immédiatement les entrées trop anciennes. 0 vide le tampon et le désactive.
    /// </summary>
    /// <param name="minutes">Nouvelle durée en minutes (0 à 60).</param>
    public void SetBufferMinutes(int minutes)
    {
        lock (_lock)
        {
            if (minutes is < 0 or > 60)
                throw new ArgumentOutOfRangeException(nameof(minutes), "Le tampon doit être entre 0 et 60 minutes.");

            _bufferMinutes = minutes;
            if (minutes == 0)
            {
                _buffer.Clear();
                return;
            }

            PurgeExpiredBuffer(_timeProvider.GetUtcNow());
        }
    }

    /// <summary>Retourne une copie des entrées en attente d'écriture, sans les retirer.</summary>
    public IReadOnlyList<PendingEntry> PeekPending()
    {
        lock (_lock)
        {
            return _pending.ToArray();
        }
    }

    /// <summary>
    /// Retire les <paramref name="count"/> premières entrées en attente,
    /// à appeler après une écriture réussie.
    /// </summary>
    /// <param name="count">Nombre d'entrées à retirer.</param>
    /// <exception cref="ArgumentOutOfRangeException">Si count est négatif ou supérieur au nombre d'entrées en attente.</exception>
    public void AcknowledgePending(int count)
    {
        lock (_lock)
        {
            if (count < 0 || count > _pending.Count)
                throw new ArgumentOutOfRangeException(nameof(count), "Le nombre à retirer doit être entre 0 et le nombre d'entrées en attente.");

            _pending.RemoveRange(0, count);
        }
    }

    private void PurgeExpiredBuffer(DateTimeOffset reference)
    {
        if (_bufferMinutes == 0)
            return;

        var threshold = reference - TimeSpan.FromMinutes(_bufferMinutes);
        _buffer.RemoveAll(e => e.At < threshold);
    }

    private void RegisterSpeaker(Speaker? speaker)
    {
        if (speaker is null || _currentScene is null)
            return;

        if (_currentScene.Speakers.All(s => s.Key != speaker.Key))
            _currentScene.Speakers.Add(speaker);
    }

    private static Scene CopyScene(Scene source) => new()
    {
        SchemaVersion = source.SchemaVersion,
        Id = source.Id,
        Title = source.Title,
        Place = source.Place,
        StartedAt = source.StartedAt,
        EndedAt = source.EndedAt,
        Status = source.Status,
        EntryCount = source.EntryCount,
        Speakers = new List<Speaker>(source.Speakers),
        ExcludedSpeakers = new HashSet<string>(source.ExcludedSpeakers),
        ExcludedChannels = new HashSet<SceneChannel>(source.ExcludedChannels),
        Aliases = new Dictionary<string, string>(source.Aliases),
        Overrides = new Dictionary<int, EntryOverride>(source.Overrides),
        Cleaning = source.Cleaning.Copy(),
    };
}
