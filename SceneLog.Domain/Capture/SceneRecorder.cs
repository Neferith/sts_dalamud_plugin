using SceneLog.Domain.Models;

namespace SceneLog.Domain.Capture;

/// <summary>
/// Enregistre les messages capturés sans I/O sous un seul verrou. Les entrées sont
/// lues via <see cref="PeekPending"/> puis retirées par <see cref="AcknowledgePending"/>
/// après écriture réussie.
/// </summary>
public sealed class SceneRecorder : IRecordingStatus
{
    private const int MaxOutOfSelection = 50;

    private readonly TimeProvider _timeProvider;
    private readonly int _maxBufferEntries;
    private readonly object _lock = new();

    private sealed record BufferedEntry(SceneEntry Entry, bool IsLocal, string? GamePlace);

    private readonly List<BufferedEntry> _buffer = [];
    private readonly List<PendingEntry> _pending = [];
    private readonly List<Speaker> _outOfSelection = [];
    private RecorderState _state = RecorderState.Idle;
    private Scene? _currentScene;
    private int _nextId = 1;
    private int _bufferMinutes;
    private string? _lastGamePlace;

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
    /// Copie profonde de la scène courante ou de la dernière terminée, sous le verrou.
    /// Null si aucune scène ; utiliser <see cref="UpdateCurrentScene"/> pour la modifier.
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
        get
        {
            lock (_lock)
            {
                PurgeExpiredBuffer(_timeProvider.GetUtcNow());
                return _buffer.Count;
            }
        }
    }

    /// <summary>Nombre d'entrées en attente d'écriture.</summary>
    public int PendingCount
    {
        get { lock (_lock) return _pending.Count; }
    }

    /// <summary>
    /// Identifiants des scènes ayant des entrées en attente.
    /// Seuls les identifiants sont copiés sous le verrou.
    /// </summary>
    public IReadOnlySet<Guid> PendingSceneIds
    {
        get { lock (_lock) return _pending.Select(p => p.SceneId).ToHashSet(); }
    }

    /// <summary>
    /// Personnes ayant parlé hors sélection, de la plus récente à la plus ancienne
    /// (50 maximum, noms seulement). Propre au mode Selected, sans les personnes
    /// ajoutées à la sélection.
    /// </summary>
    public IReadOnlyList<Speaker> OutOfSelectionSpeakers
    {
        get
        {
            lock (_lock)
            {
                if (_currentScene is null || _currentScene.ParticipantMode != ParticipantMode.Selected)
                    return [];

                return _outOfSelection.Where(s => !IsInSelection(s)).ToArray();
            }
        }
    }

    /// <summary>
    /// Personnes récentes du tampon avant le démarrage, par clé et de la plus récente
    /// à la plus ancienne. Noms seulement, sans joueur local ni message sans locuteur ;
    /// le filtrage de la sélection se fait à l'affichage.
    /// </summary>
    public IReadOnlyList<Speaker> RecentBufferSpeakers
    {
        get
        {
            lock (_lock)
            {
                PurgeExpiredBuffer(_timeProvider.GetUtcNow());

                var seen = new HashSet<string>();
                var result = new List<Speaker>();
                for (var i = _buffer.Count - 1; i >= 0; i--)
                {
                    var buffered = _buffer[i];
                    if (buffered.IsLocal || buffered.Entry.Speaker is null)
                        continue;
                    if (seen.Add(buffered.Entry.Speaker.Key))
                        result.Add(buffered.Entry.Speaker);
                }
                return result;
            }
        }
    }

    /// <summary>Traite un message à l'heure courante ; un texte vide après nettoyage est ignoré.</summary>
    /// <param name="isLocal">
    /// Flag posé par le mapper pour identifier le joueur local, toujours enregistré.
    /// Jamais écrit sur disque.
    /// </param>
    /// <param name="gamePlace">Lieu du jeu au moment du message (cache du plugin), null si inconnu.</param>
    public void Capture(SceneChannel channel, int? channelIndex, Speaker? speaker, string text, bool isLocal = false, string? gamePlace = null)
        => Capture(channel, channelIndex, speaker, text, _timeProvider.GetUtcNow(), isLocal, gamePlace);

    /// <summary>
    /// Traite un message à une heure donnée : tampon en Idle, file en Recording, ignoré
    /// en pause ou hors sélection en mode Selected. Un changement de lieu précède le message
    /// retenu dans le même verrou ; les messages ignorés ne le déclenchent pas.
    /// </summary>
    public void Capture(SceneChannel channel, int? channelIndex, Speaker? speaker, string text, DateTimeOffset at, bool isLocal = false, string? gamePlace = null)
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
                if (!IsAllowed(speaker, isLocal))
                {
                    TrackOutOfSelection(speaker, isLocal);
                    return;
                }

                WritePlaceChangeIfNeeded(gamePlace, at);

                var entry = new SceneEntry(_nextId++, at, channel, channelIndex, speaker, sanitized);
                _pending.Add(new PendingEntry(_currentScene!.Id, entry));
                _currentScene.EntryCount++;
                RegisterSpeaker(speaker);
                return;
            }

            // En Idle, le tampon conserve tout en mémoire ; le filtre s'applique à la promotion.
            if (_bufferMinutes == 0)
                return;

            PurgeExpiredBuffer(at);
            _buffer.Add(new BufferedEntry(new SceneEntry(0, at, channel, channelIndex, speaker, sanitized), isLocal, gamePlace));
            if (_buffer.Count > _maxBufferEntries)
                _buffer.RemoveRange(0, _buffer.Count - _maxBufferEntries);
        }
    }

    /// <summary>
    /// Écrit un PlaceChange avant un message retenu si le lieu change, sous le verrou
    /// et à la même heure. Un lieu null ou vide est ignoré, le premier lieu connu est
    /// seulement mémorisé et les PlaceChange ne comptent pas dans EntryCount.
    /// </summary>
    private void WritePlaceChangeIfNeeded(string? gamePlace, DateTimeOffset at)
    {
        if (string.IsNullOrEmpty(gamePlace))
            return;

        if (_lastGamePlace is null)
        {
            _lastGamePlace = gamePlace;
            return;
        }

        if (gamePlace == _lastGamePlace)
            return;

        _pending.Add(new PendingEntry(_currentScene!.Id,
            new SceneEntry(_nextId++, at, SceneChannel.PlaceChange, null, null, gamePlace)));
        _lastGamePlace = gamePlace;
    }

    /// <summary>
    /// Démarre une scène et vide le tampon sans vider la file d'écriture.
    /// Réinitialise aussi la liste des personnes hors sélection.
    /// </summary>
    /// <param name="title">Titre de la scène.</param>
    /// <param name="place">Lieu de la scène.</param>
    /// <param name="includeRecentBuffer">
    /// Si true, promeut le tampon et utilise l'heure de la première entrée retenue pour
    /// <see cref="Scene.StartedAt"/>, ou l'heure du démarrage si aucune.
    /// </param>
    /// <param name="participantMode">Mode de choix des participants (Everyone par défaut).</param>
    /// <param name="selectedParticipants">
    /// Participants copiés dans la scène. En Selected, le tampon est filtré à la promotion
    /// et les messages hors sélection sont ignorés.
    /// </param>
    /// <param name="gamePlace">
    /// Lieu du jeu distinct du lieu modifiable <paramref name="place"/>. Initialise
    /// <see cref="Scene.StartGamePlace"/> et le dernier lieu connu.
    /// </param>
    public void Start(
        string title,
        string place,
        bool includeRecentBuffer,
        ParticipantMode participantMode = ParticipantMode.Everyone,
        IReadOnlyList<Speaker>? selectedParticipants = null,
        string? gamePlace = null)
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
                ParticipantMode = participantMode,
                SelectedParticipants = selectedParticipants?.ToList() ?? [],
                StartGamePlace = gamePlace,
            };

            _currentScene = scene;
            _nextId = 1;
            _lastGamePlace = gamePlace;
            _outOfSelection.Clear();

            if (includeRecentBuffer && _buffer.Count > 0)
            {
                var retained = _buffer.Where(b => IsAllowed(b.Entry.Speaker, b.IsLocal)).ToList();
                if (retained.Count > 0)
                    scene.StartedAt = retained[0].Entry.At;

                foreach (var buffered in retained)
                {
                    // Même règle de lieu sur les seules entrées retenues : la scène peut
                    // commencer par un PlaceChange.
                    WritePlaceChangeIfNeeded(buffered.GamePlace, buffered.Entry.At);

                    var promoted = buffered.Entry with { Id = _nextId++ };
                    _pending.Add(new PendingEntry(scene.Id, promoted));
                    RegisterSpeaker(promoted.Speaker);
                }
                scene.EntryCount = retained.Count;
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

    /// <summary>Termine la scène, repasse à l'état idle et vide la liste hors sélection.</summary>
    public void Stop()
    {
        lock (_lock)
        {
            if (_state == RecorderState.Idle)
                throw new InvalidOperationException("Aucune scène en cours.");

            _currentScene!.Status = SceneStatus.Finished;
            _currentScene.EndedAt = _timeProvider.GetUtcNow();
            _state = RecorderState.Idle;
            _outOfSelection.Clear();
        }
    }

    /// <summary>
    /// Reprend une scène interrompue à partir de son contenu relu, sans modifier ni
    /// conserver l'objet fourni. Recalcule le prochain Id, EntryCount et Speakers sans
    /// vider la file d'écriture.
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
            _outOfSelection.Clear();

            var copy = CopyScene(scene);
            copy.Status = SceneStatus.Recording;
            // EntryCount exclut les PlaceChange ; le prochain Id tient compte de toutes les entrées.
            copy.EntryCount = existingEntries.Count(e => e.Channel != SceneChannel.PlaceChange);
            copy.Speakers = SceneSpeakers.FromEntries(existingEntries);

            // Dernier lieu connu : dernier PlaceChange, sinon StartGamePlace. Sans lieu
            // connu, le premier message le mémorise sans rien écrire.
            _lastGamePlace = existingEntries
                .LastOrDefault(e => e.Channel == SceneChannel.PlaceChange)?.Text
                ?? copy.StartGamePlace;

            _currentScene = copy;
            _nextId = existingEntries.Count == 0 ? 1 : existingEntries.Max(e => e.Id) + 1;
            _state = RecorderState.Recording;
        }
    }

    /// <summary>
    /// Applique une modification à la scène interne sous le verrou.
    /// Exception si aucune scène n'existe.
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
    /// Change la durée du tampon et purge les entrées expirées.
    /// Zéro vide et désactive le tampon.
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

    /// <summary>Retire les <paramref name="count"/> premières entrées après une écriture réussie.</summary>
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
        _buffer.RemoveAll(e => e.Entry.At < threshold);
    }

    /// <summary>
    /// Le joueur local est toujours autorisé. En Selected, les autres messages exigent
    /// un locuteur dans la sélection ; aucune comparaison de noms avec le joueur local.
    /// </summary>
    private bool IsAllowed(Speaker? speaker, bool isLocal)
    {
        if (isLocal)
            return true;
        if (_currentScene is null || _currentScene.ParticipantMode == ParticipantMode.Everyone)
            return true;
        return speaker is not null && IsInSelection(speaker);
    }

    private bool IsInSelection(Speaker speaker)
        => _currentScene is not null
           && _currentScene.ParticipantMode == ParticipantMode.Selected
           && _currentScene.SelectedParticipants.Any(p => p.Matches(speaker));

    /// <summary>
    /// Noms seulement, sans texte, par clé et de la plus récente à la plus ancienne
    /// (50 maximum). Le joueur local et les locuteurs null ne sont pas suivis.
    /// </summary>
    private void TrackOutOfSelection(Speaker? speaker, bool isLocal)
    {
        if (speaker is null || isLocal)
            return;
        if (_currentScene is null || _currentScene.ParticipantMode != ParticipantMode.Selected)
            return;

        _outOfSelection.RemoveAll(s => s.Key == speaker.Key);
        _outOfSelection.Insert(0, speaker);
        if (_outOfSelection.Count > MaxOutOfSelection)
            _outOfSelection.RemoveAt(_outOfSelection.Count - 1);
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
        StartGamePlace = source.StartGamePlace,
        StartedAt = source.StartedAt,
        EndedAt = source.EndedAt,
        Status = source.Status,
        EntryCount = source.EntryCount,
        Speakers = new List<Speaker>(source.Speakers),
        ExcludedSpeakers = new HashSet<string>(source.ExcludedSpeakers),
        ExcludedChannels = new HashSet<SceneChannel>(source.ExcludedChannels),
        ParticipantMode = source.ParticipantMode,
        SelectedParticipants = new List<Speaker>(source.SelectedParticipants),
        Aliases = new Dictionary<string, string>(source.Aliases),
        Overrides = new Dictionary<int, EntryOverride>(source.Overrides),
        Cleaning = source.Cleaning.Copy(),
    };
}
