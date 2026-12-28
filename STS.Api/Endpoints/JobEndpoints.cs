using Microsoft.AspNetCore.Mvc;
using Sts.Domain.Content.DataSources;
using STS.Export;

namespace Sts.Api.Endpoints;

/// <summary>
/// Export de la fiche vierge d'un job, ouvert aux membres : ils la téléchargent depuis le site.
/// Le reste des routes des jobs est dans <see cref="ReferenceEndpoints"/>.
/// </summary>
public static class JobEndpoints
{
    /// <summary>Enregistre la route d'export.</summary>
    /// <param name="app">Application à compléter.</param>
    public static void MapJobEndpoints(this WebApplication app)
    {
        app.MapGet("/api/jobs/{id}/export/pdf", ExportPdf)
            .WithTags("Jobs")
            .RequireAuthorization()
            .WithName("ExportJobPdf")
            .WithSummary("Exporte la fiche vierge du job au format PDF (parchemin).")
            .Produces<FileContentResult>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> ExportPdf(
        string id, IReferenceDataSource source, IExportJobSheetPdfUseCase exportJobSheet)
    {
        var job = source.Load().Jobs.Find(job => job.Id == id);
        if (job is null) return Results.NotFound($"Job '{id}' introuvable.");

        var pdfBytes = await exportJobSheet.ExecuteAsync(id);
        var safeName = job.Name.Replace(" ", "_");
        return Results.File(pdfBytes, "application/pdf", $"{safeName}_fiche.pdf");
    }
}
