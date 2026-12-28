using System.Text.Json;

namespace Sts.Api.Services;

/// <summary>
/// Sert le <c>data.json</c> au format de la version 25.5, sans jamais le modifier.
/// Les données à jour sont en base : voir <see cref="Sts.Domain.Content.DataSources.IReferenceDataSource"/>.
/// </summary>
public class DataService
{
    private static readonly JsonDocumentOptions JsonOptions = new() { CommentHandling = JsonCommentHandling.Skip };

    private readonly string _rawJson;

    /// <summary>
    /// Lit et contrôle le fichier. Une erreur empêche l'API de démarrer.
    /// Le contrôle n'emploie pas le modèle du domaine : il suit la version en cours, ce format est figé.
    /// </summary>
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
        using var document = JsonDocument.Parse(_rawJson, JsonOptions);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("data.json ne contient pas un objet.");

        logger.LogInformation(
            "data.json (25.5) chargé depuis {Path} — {Jobs} jobs, {Traits} traits, {Abilities} compétences, {Actions} actions.",
            path, Count("jobs"), Count("traits"), Count("abilities"), Count("actions"));

        int Count(string list)
            => document.RootElement.TryGetProperty(list, out var items) && items.ValueKind == JsonValueKind.Array
                ? items.GetArrayLength()
                : 0;
    }

    /// <summary>Contenu du fichier, inchangé.</summary>
    /// <returns>Le JSON tel qu'il est sur le disque.</returns>
    public string GetRawJson() => _rawJson;
}
