using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;

namespace SceneLog.Domain.Export;

/// <summary>Format d'export (lot 7.2).</summary>
public enum ExportFormat
{
    /// <summary>Markdown (.md).</summary>
    Markdown,
    /// <summary>HTML autonome (.html).</summary>
    Html,
    /// <summary>Texte pour Discord (.txt), découpé en blocs.</summary>
    Discord,
}

/// <summary>Résultat d'une préparation d'export (lots 7.2 et 8.5).</summary>
/// <param name="Text">Texte du format demandé (à enregistrer / copier ; aperçu brut pour Markdown).</param>
/// <param name="FileName">Nom de fichier proposé (titre APRÈS remplacement d'alias).</param>
/// <param name="DiscordBlocks">Blocs Discord (vides hors format Discord).</param>
/// <param name="HasVisibleLines">Indique au moins une ligne visible (sinon boutons désactivés).</param>
/// <param name="Title">Titre de la scène APRÈS remplacement d'alias (affiché en haut de la fenêtre).</param>
/// <param name="Prepared">Export préparé exposé (lot 8.5) : l'aperçu HTML est construit DEPUIS lui.</param>
/// <param name="HtmlPreview">Aperçu HTML mis en forme (format HTML seulement, null sinon).</param>
public sealed record PreparedSceneExport(
    string Text,
    string FileName,
    IReadOnlyList<string> DiscordBlocks,
    bool HasVisibleLines,
    string Title,
    PreparedExport Prepared,
    ExportPreview? HtmlPreview);

/// <summary>Prépare l'export d'une scène (lot 7.2). Domain pur, testée.</summary>
public interface IPrepareSceneExportUseCase
{
    /// <summary>
    /// Lit les entrées et les métadonnées (règles partagées via <see cref="ISceneReader"/>),
    /// nettoie, exporte. Retourne null si la scène n'existe pas (supprimée).
    /// Aucune modification de la scène.
    /// </summary>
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
            return null; // scène supprimée

        // Fusion disque + file, dédupliquée par Id (une entrée écrite entre les
        // deux lectures ne doit ni disparaître ni doubler).
        var entries = SceneReading.MergeEntries(read.Page.Entries, read.Pending);
        var cleaned = SceneCleaner.Clean(read.Scene, entries);

        // UNE seule préparation : titre remplacé (nom de fichier) + texte.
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

        // Aperçu HTML mis en forme (lot 8.5) : construit DEPUIS le PreparedExport
        // (mêmes alias, lignes et en-tête que le fichier). Plus de Markdown généré
        // pour le format HTML ; l'aperçu Markdown brut est le texte lui-même.
        var htmlPreview = format == ExportFormat.Html
            ? ExportPreviewBuilder.Build(prepared)
            : null;

        return new PreparedSceneExport(text, fileName, blocks, cleaned.Lines.Count > 0,
            prepared.Title, prepared, htmlPreview);
    }
}
