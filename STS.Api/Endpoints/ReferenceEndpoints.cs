using System.Text;
using System.Text.Json;
using Sts.Api.Auth;
using Sts.Domain.Content.DataSources;
using Sts.Domain.Content.Models;
using Sts.Domain.Content.UseCases;
using Sts.Domain.DataSource;

namespace Sts.Api.Endpoints;

/// <summary>
/// Lecture et modification des données de référence par l'admin. Mêmes routes pour chaque sorte d'élément.
/// Tous les endpoints exigent le rôle admin.
/// </summary>
public static class ReferenceEndpoints
{
    /// <summary>Enregistre les routes de chaque sorte d'élément.</summary>
    /// <param name="app">Application à compléter.</param>
    public static void MapReferenceEndpoints(this WebApplication app)
    {
        app.MapItems<CharacteristicData>("characteristics", "Characteristics");
        app.MapItems<ActionTypeData>("action-types", "ActionTypes");
        app.MapItems<ActionData>("actions", "Actions");
        app.MapItems<TraitData>("traits", "Traits");
        app.MapItems<JobData>("jobs", "Jobs");
        app.MapItems<AbilityData>("abilities", "Abilities");
    }

    private static void MapItems<T>(this WebApplication app, string route, string tag) where T : class, IHasId
    {
        var group = app.MapGroup($"/api/{route}")
            .WithTags(tag)
            .RequireAuthorization(AuthorizationPolicies.Admin);

        group.MapGet("/", (IReferenceDataSource source) => Results.Ok(source.Load().ListOf<T>()))
            .WithSummary("Retourne tous les éléments.")
            .Produces<List<T>>();

        group.MapGet("/{id}", (string id, IReferenceDataSource source) => Get<T>(id, source))
            .WithSummary("Retourne un élément par son identifiant.")
            .Produces<T>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", (HttpRequest request, ICreateReferenceItemUseCase<T> create) => CreateAsync(request, create))
            .WithSummary("Crée un élément.")
            .Accepts<T>("application/json")
            .Produces<T>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPut("/{id}", (string id, HttpRequest request, IUpdateReferenceItemUseCase<T> update)
                => UpdateAsync(id, request, update))
            .WithSummary("Remplace un élément.")
            .Accepts<T>("application/json")
            .Produces<T>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id}", (string id, IDeleteReferenceItemUseCase<T> delete) => DeleteAsync(id, delete))
            .WithSummary("Supprime un élément que rien n'utilise.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static IResult Get<T>(string id, IReferenceDataSource source) where T : class, IHasId
        => source.Load().ListOf<T>().Find(item => item.Id == id) is { } item ? Results.Ok(item) : NotFound(id);

    private static async Task<IResult> CreateAsync<T>(HttpRequest request, ICreateReferenceItemUseCase<T> create)
        where T : class, IHasId
    {
        var (item, error) = await ReadAsync<T>(request);
        if (item is null) return Text(error, StatusCodes.Status400BadRequest);

        var result = await create.ExecuteAsync(item);
        return result.Status switch
        {
            ReferenceChangeStatus.Done => Results.Created($"{request.Path}/{Uri.EscapeDataString(item.Id)}", item),
            ReferenceChangeStatus.Duplicate => Text($"L'identifiant « {item.Id} » est déjà pris.", StatusCodes.Status409Conflict),
            _ => Text(Lines(result), StatusCodes.Status400BadRequest),
        };
    }

    private static async Task<IResult> UpdateAsync<T>(string id, HttpRequest request, IUpdateReferenceItemUseCase<T> update)
        where T : class, IHasId
    {
        var (item, error) = await ReadAsync<T>(request);
        if (item is null) return Text(error, StatusCodes.Status400BadRequest);

        var result = await update.ExecuteAsync(id, item);
        return result.Status switch
        {
            ReferenceChangeStatus.Done => Results.Ok(item),
            ReferenceChangeStatus.NotFound => NotFound(id),
            _ => Text(Lines(result), StatusCodes.Status400BadRequest),
        };
    }

    private static async Task<IResult> DeleteAsync<T>(string id, IDeleteReferenceItemUseCase<T> delete)
        where T : class, IHasId
    {
        var result = await delete.ExecuteAsync(id);
        return result.Status switch
        {
            ReferenceChangeStatus.Done => Results.NoContent(),
            ReferenceChangeStatus.NotFound => NotFound(id),
            _ => Text($"Suppression impossible, encore utilisé :\n{Lines(result)}", StatusCodes.Status409Conflict),
        };
    }

    /// <summary>Lecture stricte : un champ que le modèle ne connaît pas serait perdu en silence.</summary>
    private static async Task<(T? Item, string Error)> ReadAsync<T>(HttpRequest request) where T : class
    {
        using var reader = new StreamReader(request.Body);
        try
        {
            return (ReferenceJson.Parse<T>(await reader.ReadToEndAsync()), string.Empty);
        }
        catch (JsonException exception)
        {
            return (null, $"Demande illisible : {exception.Message}");
        }
    }

    private static IResult NotFound(string id) => Text($"« {id} » est introuvable.", StatusCodes.Status404NotFound);

    private static string Lines(ReferenceChangeResult result) => string.Join('\n', result.Problems);

    /// <summary>Texte simple : l'admin affiche la réponse telle quelle, un JSON montrerait des codes à la place des accents.</summary>
    private static IResult Text(string message, int status) => Results.Text(message, "text/plain", Encoding.UTF8, status);
}
