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
using SceneLog.Resources;

namespace SceneLog.Repository;

/// <summary>Stocke les métadonnées dans scene.json et les entrées en ajout seul dans entries.jsonl, en UTF-8 sans BOM.</summary>
/// <remarks>Un dossier sans scene.json est reconstruit depuis son journal, sans écriture.</remarks>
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

    /// <summary>Partage de lecture permettant le remplacement atomique et les écritures concurrentes.</summary>
    public const FileShare SceneJsonReadShare = FileShare.ReadWrite | FileShare.Delete;

    private readonly string _scenesRoot;
    private readonly Func<string, FileMode, FileAccess, FileShare, Stream>? _streamFactory;
    private readonly ISceneLogLogger? _logger;
    private readonly HashSet<Guid> _loggedUnreadableSceneIds = [];
    private readonly object _unreadableLogLock = new();

    /// <summary>Initialise le repository.</summary>
    /// <param name="streamFactory">Flux injectable pour simuler les échecs d'écriture dans les tests ; null utilise les fichiers.</param>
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
                continue;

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
                    scenes.Add(await ReconstructFromJournalAsync(id));
                    MarkReadable(id);
                }
            }
            catch (Exception ex)
            {
                // Une erreur technique peut contenir le chemin : seul un message de scène sûr est affiché.
                var reason = SceneException.GetSceneId(ex) is not null
                    ? ex.Message
                    : Strings.SceneReadImpossibleError;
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
            return null;

        // Reconstruction depuis le journal, sans écriture.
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
            offset = 0; // Si le fichier a été remplacé, relire depuis le début ; la fusion déduplique par Id
        stream.Seek(offset, SeekOrigin.Begin);

        using var reader = new StreamReader(stream, Utf8NoBom);
        var text = await reader.ReadToEndAsync();

        var entries = new List<SceneEntry>();
        var ignored = 0;
        var seenIds = new HashSet<int>();
        var consumedBytes = 0L;

        var endsWithNewline = text.EndsWith('\n');
        var lines = text.Split('\n');

        var lineCount = lines.Length - (endsWithNewline ? 1 : 0);

        for (var i = 0; i < lineCount; i++)
        {
            var line = lines[i];
            var terminated = endsWithNewline || i < lineCount - 1;

            if (line.Length == 0)
            {
                if (terminated)
                    consumedBytes += 1;
                continue;
            }

            if (TryParseEntry(line, out var entry))
            {
                if (seenIds.Add(entry!.Id))
                    entries.Add(entry);

                // Une ligne valide non terminée est incluse sans faire avancer l'offset : elle sera relue puis dédupliquée par Id.
                if (terminated)
                    consumedBytes += Utf8NoBom.GetByteCount(line) + 1;
            }
            else if (terminated)
            {
                // Seule une ligne invalide terminée est comptée et consommée ; une ligne tronquée sera relue.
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
                    continue; // Dernière ligne tronquée : ignorée et non comptée.
                ignored++;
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

       await PrepareLastLineForAppendAsync(path);

        // Écrire le groupe en une seule opération pour éviter les ajouts partiels.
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
                    // Restaurer la longueur initiale pour éviter une ligne coupée ou un doublon.
                    stream.SetLength(originalLength);
                }
                catch
                {
                    // Si le retour arrière échoue aussi, on laisse remonter l'exception d'origine.
                }
                throw;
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
            throw new InvalidOperationException(Strings.SceneDeleteOutsideRootError);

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

            // Le verrou préserve aussi l'ordre avec une lecture concurrente qui rendrait le dossier lisible.
            logger.Error(exception, $"[SceneLog] Dossier illisible pour la scène {sceneId}.");
        }
    }

    private string SceneDir(Guid id) => Path.Combine(_scenesRoot, id.ToString());

    private string SceneJsonPath(Guid id) => Path.Combine(SceneDir(id), "scene.json");

    private string EntriesPath(Guid id) => Path.Combine(SceneDir(id), "entries.jsonl");

    /// <summary>Ligne valide si le JSON est désérialisable, avec Id &gt; 0 et Text non vide.</summary>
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

    /// <summary>Lit scene.json et exige un Id identique au dossier et SchemaVersion = 1.</summary>
    private static async Task<Scene> ReadSceneJsonAsync(Guid sceneId, string path)
    {
        string json;
        try
        {
           await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, SceneJsonReadShare);
            using var reader = new StreamReader(stream, Utf8NoBom);
            json = await reader.ReadToEndAsync();
        }
        catch (Exception ex)
        {
            throw SceneDataError(sceneId, Strings.SceneJsonUnreadableError, ex);
        }

        Scene? scene;
        try
        {
            scene = JsonSerializer.Deserialize<Scene>(json, SceneJsonOptions);
        }
        catch (JsonException ex)
        {
            throw SceneDataError(sceneId, Strings.SceneJsonInvalidError, ex);
        }

        if (scene is null)
            throw SceneDataError(sceneId, Strings.SceneJsonEmptyError);
        if (scene.Id != sceneId)
            throw SceneDataError(sceneId, Strings.SceneJsonIdMismatchError);
        if (scene.SchemaVersion != 1)
            throw SceneDataError(sceneId, string.Format(Strings.SceneSchemaVersionUnsupportedError, scene.SchemaVersion));

        return scene;
    }

    /// <summary>Reconstruit les métadonnées depuis le journal sans écriture, ou échoue si aucune entrée valide n'existe.</summary>
    private async Task<Scene> ReconstructFromJournalAsync(Guid sceneId)
    {
        var result = await LoadEntriesAsync(sceneId);
        if (result.Entries.Count == 0)
            throw SceneDataError(sceneId, Strings.SceneReconstructionEmptyError);

        var entries = result.Entries;
        return new Scene
        {
            Id = sceneId,
            Title = Strings.RecoveredSceneTitle,
            Status = SceneStatus.Recording,
            StartedAt = entries[0].At,
            // Les changements de lieu ne comptent pas comme des lignes.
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

    /// <summary>Prépare la dernière ligne pour un ajout : conserve une ligne valide en terminant par un saut de ligne, et retire une ligne tronquée.</summary>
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
            return;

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
           stream.Seek(0, SeekOrigin.End);
            var newlineBytes = Utf8NoBom.GetBytes("\n");
            await stream.WriteAsync(newlineBytes.AsMemory());
        }
        else
        {
           stream.SetLength(lineStart);
        }
    }
}
