using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;

namespace SceneLog.Domain.Export;

/// <summary>Format d'export.</summary>
public enum ExportFormat
{
    /// <summary>Markdown (.md).</summary>
    Markdown,
    /// <summary>HTML autonome (.html).</summary>
    Html,
    /// <summary>Texte pour Discord (.txt), découpé en blocs.</summary>
    Discord,
}

/// <summary>Résultat d'une préparation d'export.</summary>
/// <param name="Text">Texte du format demandé (à enregistrer / copier ; aperçu brut pour Markdown).</param>
/// <param name="FileName">Nom de fichier proposé, avec le titre après remplacement d'alias.</param>
/// <param name="DiscordBlocks">Blocs Discord (vides hors format Discord).</param>
/// <param name="HasVisibleLines">Indique au moins une ligne visible (sinon boutons désactivés).</param>
/// <param name="Title">Titre de la scène après remplacement d'alias, affiché en haut de la fenêtre.</param>
/// <param name="HtmlPreview">Aperçu HTML mis en forme (format HTML seulement, null sinon).</param>
public sealed record PreparedSceneExport(
    string Text,
    string FileName,
    IReadOnlyList<string> DiscordBlocks,
    bool HasVisibleLines,
    string Title,
    ExportPreview? HtmlPreview);

/// <summary>Prépare l'export d'une scène. Domain pur, testée.</summary>
public interface IPrepareSceneExportUseCase
{
    /// <summary>Lit, nettoie et exporte une scène sans la modifier. Retourne null si elle n'existe plus.</summary>
    Task<PreparedSceneExport?> ExecuteAsync(Guid sceneId, ExportFormat format, ExportOptions options);
}

/// <inheritdoc/>
public sealed class PrepareSceneExportUseCase : IPrepareSceneExportUseCase
{
    private readonly ISceneReader _reader;
    private readonly TimeZoneInfo _timeZone;
    private readonly ExportPreparer _preparer;
    private readonly MarkdownExporter _markdown;
    private readonly HtmlExporter _html;
    private readonly DiscordExporter _discord;

    public PrepareSceneExportUseCase(ISceneReader reader, TimeZoneInfo timeZone,
        IReadOnlyDictionary<SceneChannel, string> channelLabels)
    {
        _reader = reader;
        _timeZone = timeZone;
        _preparer = new ExportPreparer(timeZone, channelLabels);
        _markdown = new MarkdownExporter(timeZone, channelLabels);
        _html = new HtmlExporter(timeZone, channelLabels);
        _discord = new DiscordExporter(timeZone, channelLabels);
    }

    /// <inheritdoc/>
    public async Task<PreparedSceneExport?> ExecuteAsync(Guid sceneId, ExportFormat format, ExportOptions options)
    {
        var read = await _reader.ReadAsync(sceneId, offset: 0);
        if (read.Scene is null)
            return null;

        // Fusion disque et file dédupliquée par Id pour ne perdre ni doubler une entrée.
        var entries = SceneReading.MergeEntries(read.Page.Entries, read.Pending);
        var cleaned = SceneCleaner.Clean(read.Scene, entries);

        // Une seule préparation fournit le titre remplacé et le texte.
        var prepared = _preparer.Prepare(read.Scene, cleaned, options);
        var exporter = format switch
        {
            ExportFormat.Markdown => (ISceneExporter)_markdown,
            ExportFormat.Html => _html,
            ExportFormat.Discord => _discord,
            _ => _markdown,
        };
        var text = exporter.ExportPrepared(prepared);

        var fileName = ExportFileName.Build(read.Scene.StartedAt, _timeZone, prepared.Title, exporter.FileExtension);
        var blocks = format == ExportFormat.Discord
            ? _discord.Split(text)
            : (IReadOnlyList<string>)[];

        // Aperçu HTML construit depuis le même export préparé que le fichier.
        var htmlPreview = format == ExportFormat.Html
            ? ExportPreviewBuilder.Build(prepared)
            : null;

        return new PreparedSceneExport(text, fileName, blocks, cleaned.Lines.Count > 0,
            prepared.Title, htmlPreview);
    }
}
