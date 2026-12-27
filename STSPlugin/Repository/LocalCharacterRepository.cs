using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Sts.Domain.Character;

namespace STSPlugin.Repository;

/// <summary>
/// Implémentation locale de <see cref="ICharacterRepository"/>.
/// Stocke chaque personnage dans un fichier JSON séparé nommé <c>{id}.json</c>
/// dans le dossier de configuration du plugin.
/// </summary>
public class LocalCharacterRepository : ICharacterRepository
{
    private readonly string _directory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented        = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <param name="directory">Chemin absolu du dossier de stockage des fiches.</param>
    public LocalCharacterRepository(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Character>> GetAllAsync()
    {
        var characters = new List<Character>();

        foreach (var file in Directory.GetFiles(_directory, "*.json"))
        {
            var character = await LoadFileAsync(file);
            if (character != null)
                characters.Add(character);
        }

        return [.. characters.OrderBy(c => c.Name)];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Character>> GetByUserIdAsync(Guid userId)
    {
        var all = await GetAllAsync();
        return [.. all.Where(c => c.UserId == userId)];
    }

    /// <inheritdoc/>
    public async Task<Character?> GetByIdAsync(Guid id)
    {
        var path = FilePath(id);
        return File.Exists(path) ? await LoadFileAsync(path) : null;
    }

    /// <inheritdoc/>
    public async Task SaveAsync(Character character)
    {
        var json = JsonSerializer.Serialize(character, JsonOptions);
        await File.WriteAllTextAsync(FilePath(character.Id), json);
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid id)
    {
        var path = FilePath(id);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    // ── Privé ─────────────────────────────────────────────────────────────────

    private string FilePath(Guid id) => Path.Combine(_directory, $"{id}.json");

    private async Task<Character?> LoadFileAsync(string path)
    {
        try
        {
            var json = await File.ReadAllTextAsync(path);
            var character = JsonSerializer.Deserialize<Character>(json, JsonOptions);
            if (character is not null && LegacyKnowledge.Convert(character) is not null)
                await SaveConvertedAsync(path, character);
            return character;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Enregistre une fiche de la 25.5 mise au nouveau format, et garde l'ancienne à côté.</summary>
    private async Task SaveConvertedAsync(string path, Character character)
    {
        try
        {
            File.Copy(path, path + ".avant-26", overwrite: true);
            await SaveAsync(character);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // La fiche reste utilisable, et la conversion sera refaite au prochain chargement.
        }
    }
}
