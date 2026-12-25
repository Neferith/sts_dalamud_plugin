using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Platform;

namespace SceneLog.Repository;

/// <summary>
/// Stockage local des scènes sur disque :
/// {racine}/scenes/{id}/scene.json (métadonnées, écriture atomique) et
/// {racine}/scenes/{id}/entries.jsonl (une entrée par ligne, ajout seul).
/// UTF-8 sans BOM, énumérations en texte, accents lisibles, \n en fin de ligne.
/// Un dossier sans scene.json est reconstruit depuis son journal, sans rien écrire.
/// Aucun type Dalamud.
/// </summary>
public sealed class FileSceneRepository : ISceneRepository
{
    private static readonly JsonSerializerOptions SceneJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions EntryJsonOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Mode de partage d'ouverture de scene.json en lecture (retouches 6.1) :
    /// ReadWrite | Delete pour ne pas bloquer le remplacement atomique (AtomicFile)
    /// ni un writer concurrent.
    /// </summary>
    public const FileShare SceneJsonReadShare = FileShare.ReadWrite | FileShare.Delete;

    private readonly string _scenesRoot;
    private readonly Func<string, FileMode, FileAccess, FileShare, Stream>? _streamFactory;
    private readonly ISceneLogLogger? _logger;
    private readonly HashSet<Guid> _loggedUnreadableSceneIds = [];
    private readonly object _unreadableLogLock = new();

    /// <summary>Initialise le repository.</summary>
    /// <param name="rootDirectory">Dossier racine ; les scènes vivent dans le sous-dossier « scenes ».</param>
    /// <param name="streamFactory">
    /// Point d'injection pour les tests : fabrique le flux utilisé pour ajouter des entrées
    /// (simulation d'échecs d'écriture). Null pour les flux fichiers normaux.
    /// </param>
    /// <param name="logger">Journal des dossiers illisibles ; null désactive cette journalisation.</param>
    public FileSceneRepository(
        string rootDirectory,
        Func<string, FileMode, FileAccess, FileShare, Stream>? streamFactory = null,
        ISceneLogLogger? logger = null)
    {
        _scenesRoot = Path.Combine(rootDirectory, "scenes");
        _streamFactory = streamFactory;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<SceneLibrary> ListScenesAsync()
    {
        var scenes = new List<Scene>();
        var unreadable = new List<UnreadableScene>();

        if (!Directory.Exists(_scenesRoot))
            return new SceneLibrary(scenes, unreadable);

        foreach (var dir in Directory.EnumerateDirectories(_scenesRoot))
        {
            if (!Guid.TryParse(Path.GetFileName(dir), out var id))
                continue; // Dossier dont le nom n'est pas un Guid : ignoré.

            var scenePath = Path.Combine(dir, "scene.json");
            var entriesPath = Path.Combine(dir, "entries.jsonl");

            try
            {
                if (File.Exists(scenePath))
                {
                    scenes.Add(await ReadSceneJsonAsync(id, scenePath));
                    MarkReadable(id);
                }
                else if (File.Exists(entriesPath))
                {
                    // Pas de métadonnées : scène reconstruite depuis le journal, sans rien écrire.
                    scenes.Add(await ReconstructFromJournalAsync(id));
                    MarkReadable(id);
                }
                // Ni scene.json ni entries.jsonl : dossier vide, ignoré.
            }
            catch (Exception ex)
            {
                // Signalé sans bloquer les autres, jamais écrasé ni supprimé. Les
                // exceptions techniques peuvent contenir le chemin, donc le GUID :
                // seule l'erreur de scène au message sûr est reprise telle quelle.
                var reason = SceneException.GetSceneId(ex) is not null
                    ? ex.Message
                    : "SceneLog : lecture impossible.";
                LogUnreadable(id, ex);
                unreadable.Add(new UnreadableScene(id, reason));
            }
        }

        return new SceneLibrary(scenes.OrderByDescending(s => s.StartedAt).ToList(), unreadable);
    }

    /// <inheritdoc/>
    public async Task<Scene?> LoadSceneAsync(Guid sceneId)
    {
        var scenePath = SceneJsonPath(sceneId);
        if (File.Exists(scenePath))
            return await ReadSceneJsonAsync(sceneId, scenePath);

        if (!File.Exists(EntriesPath(sceneId)))
            return null; // La scène n'existe pas.

        // Pas de scene.json : reconstruction depuis le journal (none écriture).
        return await ReconstructFromJournalAsync(sceneId);
    }

    /// <inheritdoc/>
    public async Task<SceneEntriesPage> LoadEntriesPageAsync(Guid sceneId, long offset)
    {
        var path = EntriesPath(sceneId);
        if (!File.Exists(path))
            return new SceneEntriesPage([], 0, offset);

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (offset < 0 || offset > stream.Length)
            offset = 0; // défensif (fichier remplacé) : relire depuis le début, la fusion déduplique par Id
        stream.Seek(offset, SeekOrigin.Begin);

        using var reader = new StreamReader(stream, Utf8NoBom);
        var text = await reader.ReadToEndAsync();

        var entries = new List<SceneEntry>();
        var ignored = 0;
        var seenIds = new HashSet<int>();
        var consumedBytes = 0L;

        var endsWithNewline = text.EndsWith('\n');
        var lines = text.Split('\n');
        // Si le texte finit par « \n », le dernier élément du split est un artefact vide.
        var lineCount = lines.Length - (endsWithNewline ? 1 : 0);

        for (var i = 0; i < lineCount; i++)
        {
            var line = lines[i];
            var terminated = endsWithNewline || i < lineCount - 1;

            if (line.Length == 0)
            {
                if (terminated)
                    consumedBytes += 1; // le « \n » seul
                continue;
            }

            if (TryParseEntry(line, out var entry))
            {
                if (seenIds.Add(entry!.Id))
                    entries.Add(entry);

                // Une ligne valide NON terminée est incluse, mais l'offset ne la dépasse
                // pas : elle sera relue à la page suivante (dédupliquée par Id à la fusion).
                if (terminated)
                    consumedBytes += Utf8NoBom.GetByteCount(line) + 1;
            }
            else if (terminated)
            {
                // Ligne invalide terminée : sautée et comptée. Une ligne tronquée non
                // terminée n'est ni comptée ni consommée (règle de la lecture complète).
                ignored++;
                consumedBytes += Utf8NoBom.GetByteCount(line) + 1;
            }
        }

        return new SceneEntriesPage(entries, ignored, offset + consumedBytes);
    }

    /// <inheritdoc/>
    public async Task<SceneEntriesResult> LoadEntriesAsync(Guid sceneId)
    {
        var entries = new List<SceneEntry>();
        var ignored = 0;
        var path = EntriesPath(sceneId);
        if (!File.Exists(path))
            return new SceneEntriesResult(entries, 0);

        var content = await ReadAllTextSharedAsync(path);
        var endsWithNewline = content.EndsWith('\n');
        var lines = content.Split('\n');
        var seenIds = new HashSet<int>();

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0)
                continue;

            var isLast = i == lines.Length - 1;
            if (!TryParseEntry(line, out var entry))
            {
                if (isLast && !endsWithNewline)
                    continue; // Dernière ligne tronquée (crash) : ignorée, non comptée.
                ignored++; // Ligne invalide ailleurs : sautée et comptée.
                continue;
            }

            if (!seenIds.Add(entry!.Id))
                continue; // Doublon d'Id : seule la première entrée est conservée.

            entries.Add(entry!);
        }

        return new SceneEntriesResult(entries, ignored);
    }

    /// <inheritdoc/>
    public async Task SaveSceneAsync(Scene scene)
    {
        var json = JsonSerializer.Serialize(scene, SceneJsonOptions);
        await AtomicFile.WriteAllTextAsync(SceneJsonPath(scene.Id), json);
    }

    /// <inheritdoc/>
    public async Task AppendEntriesAsync(Guid sceneId, IReadOnlyList<SceneEntry> entries)
    {
        if (entries.Count == 0)
            return;

        Directory.CreateDirectory(SceneDir(sceneId));
        var path = EntriesPath(sceneId);

        // Même règle de validité qu'à la lecture pour la dernière ligne sans \n.
        await PrepareLastLineForAppendAsync(path);

        // Tout le groupe est sérialisé dans un seul tableau d'octets, écrit en un seul WriteAsync.
        var builder = new StringBuilder();
        foreach (var entry in entries)
            builder.Append(JsonSerializer.Serialize(entry, EntryJsonOptions)).Append('\n');
        var bytes = Utf8NoBom.GetBytes(builder.ToString());

        var stream = _streamFactory?.Invoke(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)
            ?? new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, bufferSize: 0);

        await using (stream)
        {
            var originalLength = stream.Length;
            stream.Seek(0, SeekOrigin.End);
            try
            {
                await stream.WriteAsync(bytes.AsMemory());
                await stream.FlushAsync();
            }
            catch (Exception)
            {
                try
                {
                    // Ramener le fichier à sa taille d'avant : ni ligne coupée, ni doublon.
                    stream.SetLength(originalLength);
                }
                catch
                {
                    // Si le retour arrière échoue aussi, on laisse remonter l'exception d'origine.
                }
                throw; // Exception d'origine, stack trace préservée.
            }
        }
    }

    /// <inheritdoc/>
    public Task DeleteSceneAsync(Guid sceneId)
    {
        var fullRoot = Path.GetFullPath(_scenesRoot);
        var fullDir = Path.GetFullPath(SceneDir(sceneId));

        // Sécurité : ne supprimer que {racine}/scenes/{id}, jamais ailleurs.
        if (!fullDir.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Suppression refusée en dehors du dossier des scènes.");

        if (Directory.Exists(fullDir))
            Directory.Delete(fullDir, recursive: true);

        return Task.CompletedTask;
    }

    private void MarkReadable(Guid sceneId)
    {
        lock (_unreadableLogLock)
            _loggedUnreadableSceneIds.Remove(sceneId);
    }

    private void LogUnreadable(Guid sceneId, Exception exception)
    {
        var logger = _logger;
        if (logger is null)
            return;

        lock (_unreadableLogLock)
        {
            if (!_loggedUnreadableSceneIds.Add(sceneId))
                return;

            // Garder le journal dans le verrou préserve l'ordre avec une lecture
            // concurrente qui rendrait le dossier à nouveau lisible.
            logger.Error(exception, $"[SceneLog] Dossier illisible pour la scène {sceneId}.");
        }
    }

    private string SceneDir(Guid id) => Path.Combine(_scenesRoot, id.ToString());

    private string SceneJsonPath(Guid id) => Path.Combine(SceneDir(id), "scene.json");

    private string EntriesPath(Guid id) => Path.Combine(SceneDir(id), "entries.jsonl");

    /// <summary>
    /// Règle de validité d'une ligne d'entrée, identique à la lecture et à l'ajout :
    /// JSON désérialisable, Id &gt; 0 et Text non vide.
    /// </summary>
    private static bool TryParseEntry(string line, out SceneEntry? entry)
    {
        entry = null;
        try
        {
            var parsed = JsonSerializer.Deserialize<SceneEntry>(line, EntryJsonOptions);
            if (parsed is null || parsed.Id <= 0 || string.IsNullOrEmpty(parsed.Text))
                return false;
            entry = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static InvalidDataException SceneDataError(
        Guid sceneId,
        string message,
        Exception? innerException = null)
        => SceneException.WithSceneId(new InvalidDataException(message, innerException), sceneId);

    /// <summary>Lit scene.json et le valide : Id identique au dossier et SchemaVersion = 1, sinon illisible.</summary>
    private static async Task<Scene> ReadSceneJsonAsync(Guid sceneId, string path)
    {
        string json;
        try
        {
            // Partage large : ne bloque pas le remplacement atomique ni un writer concurrent.
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, SceneJsonReadShare);
            using var reader = new StreamReader(stream, Utf8NoBom);
            json = await reader.ReadToEndAsync();
        }
        catch (Exception ex)
        {
            throw SceneDataError(sceneId, "SceneLog : scene.json illisible.", ex);
        }

        Scene? scene;
        try
        {
            scene = JsonSerializer.Deserialize<Scene>(json, SceneJsonOptions);
        }
        catch (JsonException ex)
        {
            throw SceneDataError(sceneId, "SceneLog : scene.json invalide.", ex);
        }

        if (scene is null)
            throw SceneDataError(sceneId, "SceneLog : scene.json vide.");
        if (scene.Id != sceneId)
            throw SceneDataError(sceneId, "SceneLog : scene.json contient un Id différent de celui du dossier.");
        if (scene.SchemaVersion != 1)
            throw SceneDataError(sceneId, $"SceneLog : SchemaVersion non supportée ({scene.SchemaVersion}).");

        return scene;
    }

    /// <summary>
    /// Reconstruit les métadonnées d'une scène depuis son journal, sans rien écrire :
    /// Id du dossier, titre « Scène récupérée », Status Recording, StartedAt = première
    /// entrée, EntryCount et Speakers recalculés. Exception si aucune entrée valide.
    /// </summary>
    private async Task<Scene> ReconstructFromJournalAsync(Guid sceneId)
    {
        var result = await LoadEntriesAsync(sceneId);
        if (result.Entries.Count == 0)
            throw SceneDataError(sceneId, "SceneLog : impossible de reconstruire la scène : aucune entrée valide dans le journal.");

        var entries = result.Entries;
        return new Scene
        {
            Id = sceneId,
            Title = "Scène récupérée",
            Status = SceneStatus.Recording,
            StartedAt = entries[0].At,
            // EntryCount ne compte jamais les PlaceChange (lot 5.4).
            EntryCount = entries.Count(e => e.Channel != SceneChannel.PlaceChange),
            Speakers = SceneSpeakers.FromEntries(entries),
        };
    }

    /// <summary>Lecture avec FileShare.ReadWrite : tolère une écriture concurrente.</summary>
    private static async Task<string> ReadAllTextSharedAsync(string path)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Utf8NoBom);
        return await reader.ReadToEndAsync();
    }

    /// <summary>
    /// Avant un ajout, examine la dernière ligne si le fichier ne se termine pas par \n :
    /// si elle est valide, on la conserve et on ajoute le \n manquant ; si elle est
    /// invalide (tronquée par un crash), on la retire. Même règle de validité qu'à la lecture.
    /// </summary>
    private static async Task PrepareLastLineForAppendAsync(string path)
    {
        const int blockSize = 8192;
        if (!File.Exists(path))
            return;

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read, bufferSize: 0);
        if (stream.Length == 0)
            return;

        stream.Seek(-1, SeekOrigin.End);
        if (stream.ReadByte() == '\n')
            return; // Dernière ligne complète : rien à faire.

        // Remonter par blocs jusqu'au \n précédent pour trouver le début de la dernière ligne.
        var position = stream.Length - 1;
        var lineStart = 0L;
        var buffer = new byte[blockSize];
        while (position > 0)
        {
            var blockStart = Math.Max(0, position - blockSize);
            var count = (int)(position - blockStart);
            stream.Seek(blockStart, SeekOrigin.Begin);
            stream.ReadExactly(buffer, 0, count);

            var found = false;
            for (var i = count - 1; i >= 0; i--)
            {
                if (buffer[i] == (byte)'\n')
                {
                    lineStart = blockStart + i + 1;
                    found = true;
                    break;
                }
            }
            if (found)
                break;
            position = blockStart;
        }

        stream.Seek(lineStart, SeekOrigin.Begin);
        string lastLine;
        using (var reader = new StreamReader(stream, Utf8NoBom, leaveOpen: true))
        {
            lastLine = await reader.ReadToEndAsync();
        }

        if (TryParseEntry(lastLine, out _))
        {
            // Entrée valide : la conserver et ajouter le \n manquant.
            stream.Seek(0, SeekOrigin.End);
            var newlineBytes = Utf8NoBom.GetBytes("\n");
            await stream.WriteAsync(newlineBytes.AsMemory());
        }
        else
        {
            // Ligne invalide (tronquée) : la retirer.
            stream.SetLength(lineStart);
        }
    }
}
