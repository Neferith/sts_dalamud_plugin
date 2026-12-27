using System.Text;
using Sts.Api.Services;
using Sts.Domain.Content.DataSources;
using Sts.Domain.Content.Models;

namespace Sts.Api.Endpoints;

/// <summary>Données de référence distribuées au plugin et au site. Routes publiques.</summary>
public static class DataEndpoints
{
    /// <summary>Enregistre les deux routes.</summary>
    /// <param name="app">Application à compléter.</param>
    public static void MapDataEndpoints(this WebApplication app)
    {
        app.MapGet("/api/data", (DataService dataService) => Results.Content(dataService.GetRawJson(), "application/json"))
            .WithTags("Data")
            .WithSummary("Données figées, pour les plugins jusqu'à la version 25.5.");

        app.MapGet("/api/v2/data", GetReferenceData)
            .WithTags("Data")
            .WithSummary("Données de référence à jour.")
            .Produces(StatusCodes.Status200OK, contentType: "application/json")
            .Produces(StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult GetReferenceData(IReferenceDataSource source)
    {
        var data = source.Load();
        return data.IsComplete()
            ? Results.Content(ReferenceJson.Serialize(data), "application/json", Encoding.UTF8)
            : Results.Text(
                "Données de référence absentes : lancer la commande import-reference.",
                "text/plain", Encoding.UTF8, StatusCodes.Status503ServiceUnavailable);
    }
}
