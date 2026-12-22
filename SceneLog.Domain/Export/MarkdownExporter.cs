using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>Exporteur Markdown (lot 7.1). Domain pur : aucune I/O.</summary>
public sealed class MarkdownExporter : ISceneExporter
{
    private readonly ExportPreparer _preparer;

    /// <summary>Initialise l'exporteur.</summary>
    /// <param name="timeZone">Fuseau pour les dates et heures locales.</param>
    /// <param name="channelLabels">Libellés courts des canaux, propres à l'export.</param>
    public MarkdownExporter(TimeZoneInfo timeZone, IReadOnlyDictionary<SceneChannel, string> channelLabels)
        => _preparer = new ExportPreparer(timeZone, channelLabels);

    /// <inheritdoc/>
    public string FileExtension => "md";

    /// <inheritdoc/>
    public string Export(Scene scene, CleanedScene cleaned, ExportOptions options)
        => ExportPrepared(_preparer.Prepare(scene, cleaned, options));

    /// <inheritdoc/>
    public string ExportPrepared(PreparedExport prepared)
    {
        var blocks = new List<string>();

        // En-tête déduit de Date (remplie seulement si l'en-tête est demandé).
        if (prepared.Date is not null)
        {
            if (!string.IsNullOrWhiteSpace(prepared.Title))
                blocks.Add("# " + MarkdownRender.Escape(prepared.Title, discord: false));
            blocks.Add(prepared.Place is null
                ? MarkdownRender.Escape(prepared.Date, discord: false)
                : MarkdownRender.Escape(prepared.Date, discord: false) + " — "
                  + MarkdownRender.Escape(prepared.Place, discord: false));
            if (prepared.Participants.Count > 0)
            {
                blocks.Add("Participants : " + string.Join(", ",
                    prepared.Participants.Select(p => MarkdownRender.Escape(p, discord: false))));
            }
        }

        foreach (var line in prepared.Lines)
            blocks.Add(MarkdownRender.RenderLine(line, discord: false));

        return string.Join("\n\n", blocks);
    }
}
