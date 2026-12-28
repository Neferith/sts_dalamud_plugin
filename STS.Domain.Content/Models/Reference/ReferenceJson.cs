using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Sts.Domain.DataSource;

namespace Sts.Domain.Content.Models;

/// <summary>Format JSON commun à <c>reference.json</c> et à <c>GET /api/v2/data</c>.</summary>
public static class ReferenceJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
    };

    /// <summary>Écrit les données.</summary>
    /// <param name="data">Données à écrire.</param>
    /// <returns>Le JSON indenté, avec une fin de ligne finale.</returns>
    public static string Serialize(DataModel data) => JsonSerializer.Serialize(data, Options) + "\n";

    /// <summary>Lit toutes les données.</summary>
    /// <param name="json">Contenu du fichier.</param>
    /// <returns>Les données lues.</returns>
    /// <exception cref="JsonException">JSON invalide, ou champ inconnu : il serait perdu à l'écriture.</exception>
    public static DataModel Parse(string json) => Parse<DataModel>(json);

    /// <summary>Lit un seul élément, avec les mêmes exigences.</summary>
    /// <typeparam name="T">Sorte d'élément.</typeparam>
    /// <param name="json">Contenu à lire.</param>
    /// <returns>L'élément lu.</returns>
    /// <exception cref="JsonException">JSON invalide, champ inconnu, ou liste absente.</exception>
    public static T Parse<T>(string json) where T : class
        => JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("Contenu vide.");

    /// <summary>Copie un élément, champs et listes compris.</summary>
    /// <typeparam name="T">Sorte d'élément.</typeparam>
    /// <param name="item">Élément à copier.</param>
    /// <returns>Une copie indépendante.</returns>
    public static T Copy<T>(T item) where T : class, IHasId
        => Parse<T>(JsonSerializer.Serialize(item, Options));
}
