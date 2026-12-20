using System.Text.Json;
using Sts.Api.Models;
using Sts.Api.Utils;
using Sts.Domain.DataSource;

namespace Sts.Api.Services;

/// <summary>
/// Service singleton qui gère la lecture et l'écriture du data.json.
/// Thread-safe via ReaderWriterLockSlim.
/// </summary>
public class DataService
{
    private readonly string _filePath;
    private readonly ILogger<DataService> _logger;

    private static readonly JsonSerializerOptions JsonReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private DataModel _model = new();
    private string _rawJsonCache = "{}";
    private readonly ReaderWriterLockSlim _lock = new();

    public DataService(IConfiguration configuration, ILogger<DataService> logger)
    {
        _logger = logger;

        var configured = configuration["Sts:DataFilePath"] ?? "data.json";
        _filePath = Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(AppContext.BaseDirectory, configured);

        _logger.LogInformation("DataService initialisé. Fichier : {Path}", _filePath);
        Load();
    }

    // ─── Lecture publique ──────────────────────────────────────────────────────

    /// <summary>
    /// Retourne le contenu JSON brut — utilisé par le plugin via GET /api/data.
    /// </summary>
    public string GetRawJson()
    {
        _lock.EnterReadLock();
        try { return _rawJsonCache; }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne la liste de tous les jobs.</summary>
    public List<JobData> GetJobs()
    {
        _lock.EnterReadLock();
        try { return [.. _model.Jobs]; }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne un job par son identifiant, ou null s'il n'existe pas.</summary>
    public JobData? GetJob(string id)
    {
        _lock.EnterReadLock();
        try { return _model.Jobs.FirstOrDefault(j => j.Id == id); }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne la liste de tous les traits.</summary>
    public List<TraitData> GetTraits()
    {
        _lock.EnterReadLock();
        try { return [.. _model.Traits]; }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne un trait par son identifiant, ou null s'il n'existe pas.</summary>
    public TraitData? GetTrait(string id)
    {
        _lock.EnterReadLock();
        try { return _model.Traits.FirstOrDefault(t => t.Id == id); }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne la liste de toutes les compétences.</summary>
    public List<AbilityData> GetAbilities()
    {
        _lock.EnterReadLock();
        try { return [.. _model.Abilities]; }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne une compétence par son identifiant, ou null si elle n'existe pas.</summary>
    public AbilityData? GetAbility(string id)
    {
        _lock.EnterReadLock();
        try { return _model.Abilities.FirstOrDefault(a => a.Id == id); }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne la liste de toutes les actions.</summary>
    public List<ActionData> GetActions()
    {
        _lock.EnterReadLock();
        try { return [.. _model.Actions]; }
        finally { _lock.ExitReadLock(); }
    }

    /// <summary>Retourne une action par son identifiant, ou null si elle n'existe pas.</summary>
    public ActionData? GetAction(string id)
    {
        _lock.EnterReadLock();
        try { return _model.Actions.FirstOrDefault(a => a.Id == id); }
        finally { _lock.ExitReadLock(); }
    }

    // ─── Écriture : Jobs ──────────────────────────────────────────────────────

    /// <summary>
    /// Ajoute un job.
    /// </summary>
    /// <returns>True si ajouté, false si un job avec le même Id existe déjà.</returns>
    public bool AddJob(JobData job) => Add(_model.Jobs, job);

    /// <summary>
    /// Met à jour un job existant.
    /// </summary>
    /// <returns>True si mis à jour, false si non trouvé.</returns>
    public bool UpdateJob(string id, JobData updated) => Update(_model.Jobs, id, updated);

    /// <summary>
    /// Supprime un job.
    /// </summary>
    /// <returns>True si supprimé, false si non trouvé.</returns>
    public bool DeleteJob(string id) => Delete(_model.Jobs, id);

    // ─── Écriture : Traits ────────────────────────────────────────────────────

    /// <summary>Ajoute un trait.</summary>
    /// <returns>True si ajouté, false si l'Id existe déjà.</returns>
    public bool AddTrait(TraitData trait) => Add(_model.Traits, trait);

    /// <summary>Met à jour un trait existant.</summary>
    /// <returns>True si mis à jour, false si non trouvé.</returns>
    public bool UpdateTrait(string id, TraitData updated) => Update(_model.Traits, id, updated);

    /// <summary>Supprime un trait.</summary>
    /// <returns>True si supprimé, false si non trouvé.</returns>
    public bool DeleteTrait(string id) => Delete(_model.Traits, id);

    // ─── Écriture : Abilities ─────────────────────────────────────────────────

    /// <summary>Ajoute une compétence.</summary>
    /// <returns>True si ajoutée, false si l'Id existe déjà.</returns>
    public bool AddAbility(AbilityData ability) => Add(_model.Abilities, ability);

    /// <summary>Met à jour une compétence existante.</summary>
    /// <returns>True si mise à jour, false si non trouvée.</returns>
    public bool UpdateAbility(string id, AbilityData updated) => Update(_model.Abilities, id, updated);

    /// <summary>Supprime une compétence.</summary>
    /// <returns>True si supprimée, false si non trouvée.</returns>
    public bool DeleteAbility(string id) => Delete(_model.Abilities, id);

    // ─── Écriture : Actions ───────────────────────────────────────────────────

    /// <summary>Ajoute une action.</summary>
    /// <returns>True si ajoutée, false si l'Id existe déjà.</returns>
    public bool AddAction(ActionData action) => Add(_model.Actions, action);

    /// <summary>Met à jour une action existante.</summary>
    /// <returns>True si mise à jour, false si non trouvée.</returns>
    public bool UpdateAction(string id, ActionData updated) => Update(_model.Actions, id, updated);

    /// <summary>Supprime une action.</summary>
    /// <returns>True si supprimée, false si non trouvée.</returns>
    public bool DeleteAction(string id) => Delete(_model.Actions, id);

    // ─── Privé ────────────────────────────────────────────────────────────────

    private bool Add<T>(List<T> collection, T item) where T : IHasId
    {
        _lock.EnterWriteLock();
        try
        {
            if (collection.Any(x => x.Id == item.Id)) return false;
            collection.Add(item);
            Persist();
            return true;
        }
        finally { _lock.ExitWriteLock(); }
    }

    private bool Update<T>(List<T> collection, string id, T updated) where T : IHasId
    {
        _lock.EnterWriteLock();
        try
        {
            var index = collection.FindIndex(x => x.Id == id);
            if (index < 0) return false;
            updated.Id = id;
            collection[index] = updated;
            Persist();
            return true;
        }
        finally { _lock.ExitWriteLock(); }
    }

    private bool Delete<T>(List<T> collection, string id) where T : IHasId
    {
        _lock.EnterWriteLock();
        try
        {
            var removed = collection.RemoveAll(x => x.Id == id) > 0;
            if (removed) Persist();
            return removed;
        }
        finally { _lock.ExitWriteLock(); }
    }

    /// <summary>Charge le data.json depuis le disque et initialise le modèle en mémoire.</summary>
    /// <exception cref="FileNotFoundException">Le fichier data.json est absent — l'API refuse de démarrer.</exception>
    /// <exception cref="JsonException">Le JSON est malformé ou désérialisé en modèle null.</exception>
    private void Load()
    {
        _lock.EnterWriteLock();
        try
        {
            if (!File.Exists(_filePath))
            {
                _logger.LogError("Fichier data.json introuvable : {Path}. L'API refuse de démarrer.", _filePath);
                throw new FileNotFoundException($"data.json introuvable : {_filePath}", _filePath);
            }

            var raw = File.ReadAllText(_filePath);
            var model = JsonSerializer.Deserialize<DataModel>(raw, JsonReadOptions);

            if (model is null)
            {
                _logger.LogError("Impossible de désérialiser data.json — modèle null. L'API refuse de démarrer.");
                throw new JsonException("data.json désérialisé en modèle null.");
            }

            _model = model;
            _rawJsonCache = raw;
            _logger.LogInformation(
                "data.json chargé — {Jobs} jobs, {Traits} traits, {Abilities} compétences, {Actions} actions.",
                _model.Jobs.Count, _model.Traits.Count, _model.Abilities.Count, _model.Actions.Count);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "data.json invalide — JSON malformé. L'API refuse de démarrer.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur lors du chargement de data.json. L'API refuse de démarrer.");
            throw;
        }
        finally { _lock.ExitWriteLock(); }
    }

    /// <summary>
    /// Sérialise le modèle en mémoire et l'écrit sur le disque.
    /// Doit être appelé sous verrou d'écriture.
    /// </summary>
    private void Persist()
    {
        try
        {
            var json = JsonSerializer.Serialize(_model, JsonWriteOptions);
            AtomicFile.WriteAllText(_filePath, json);
            _rawJsonCache = json;
            _logger.LogInformation("data.json persisté ({Bytes} octets).", json.Length);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur lors de l'écriture de data.json.");
            throw;
        }
    }
}
