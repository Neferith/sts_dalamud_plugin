using System.Text.Json;
using Sts.Domain.DataSource;

namespace Sts.Api.Services;

/// <summary>
/// Sert le <c>data.json</c> au format de la version 25.5, sans jamais le modifier.
/// Les données à jour sont en base : voir <see cref="Sts.Domain.Content.DataSources.IReferenceDataSource"/>.
/// </summary>
public class DataService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly string _rawJson;

    /// <summary>Lit et contrôle le fichier. Une erreur empêche l'API de démarrer.</summary>
    /// <param name="configuration">Donne le chemin, clé <c>Sts:DataFilePath</c>.</param>
    /// <param name="logger">Reçoit le résultat de la lecture.</param>
    /// <exception cref="FileNotFoundException">Le fichier est absent.</exception>
    /// <exception cref="JsonException">Le JSON est malformé ou vide.</exception>
    public DataService(IConfiguration configuration, ILogger<DataService> logger)
    {
        var configured = configuration["Sts:DataFilePath"] ?? "data.json";
        var path = Path.IsPathRooted(configured) ? configured : Path.Combine(AppContext.BaseDirectory, configured);
        if (!File.Exists(path)) throw new FileNotFoundException($"data.json introuvable : {path}", path);

        _rawJson = File.ReadAllText(path);
        var model = JsonSerializer.Deserialize<DataModel>(_rawJson, JsonOptions)
            ?? throw new JsonException("data.json désérialisé en modèle null.");
        logger.LogInformation(
            "data.json (25.5) chargé depuis {Path} — {Jobs} jobs, {Traits} traits, {Abilities} compétences, {Actions} actions.",
            path, model.Jobs.Count, model.Traits.Count, model.Abilities.Count, model.Actions.Count);
    }

    /// <summary>Contenu du fichier, inchangé.</summary>
    /// <returns>Le JSON tel qu'il est sur le disque.</returns>
    public string GetRawJson() => _rawJson;
}
