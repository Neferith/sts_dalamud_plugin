namespace SceneLog.Domain.Export;

/// <summary>Type d'élément de l'aperçu HTML mis en forme.</summary>
public enum ExportPreviewElementKind
{
    /// <summary>Titre de la scène (gros texte).</summary>
    Title,
    /// <summary>Date et lieu (« date — lieu »).</summary>
    Meta,
    /// <summary>Liste des participants.</summary>
    Participants,
    /// <summary>Ligne normale (parole, emote, émote standard, texte seul).</summary>
    Line,
    /// <summary>Citation (jets STS et /random) : fond et trait vertical.</summary>
    Quote,
    /// <summary>Changement de lieu : séparateur centré.</summary>
    Place,
}

/// <summary>
/// Élément de l'aperçu HTML composé comme le fichier exporté. La tête est incluse
/// dans Text pour permettre sa coloration.
/// </summary>
/// <param name="Kind">Type d'élément.</param>
/// <param name="Text">Texte complet affiché, tête comprise.</param>
/// <param name="Prefix">« [HH:mm] [Canal] » en style Journal, "" sinon — en tête de <see cref="Text"/>.</param>
/// <param name="Name">Nom à colorer, juste après le préfixe dans <see cref="Text"/>, null s'il n'y en a pas.</param>
/// <param name="ColorIndex">Index dans la palette (0 à 7, cycle), -1 sans nom.</param>
public sealed record ExportPreviewElement(
    ExportPreviewElementKind Kind,
    string Text,
    string Prefix,
    string? Name,
    int ColorIndex);

/// <summary>Aperçu HTML mis en forme d'un export préparé.</summary>
/// <param name="Elements">Éléments dans l'ordre d'affichage (en-tête puis lignes).</param>
/// <param name="Truncated">Plus de 200 lignes de scène (l'en-tête ne compte pas).</param>
public sealed record ExportPreview(
    IReadOnlyList<ExportPreviewElement> Elements,
    bool Truncated);

/// <summary>
/// Construit l'aperçu depuis un <see cref="PreparedExport"/>, sans relire le HTML.
/// Utilise les mêmes alias, lignes et en-tête que le fichier, avec 200 lignes de scène
/// au maximum et un indicateur de troncature.
/// </summary>
public static class ExportPreviewBuilder
{
    /// <summary>Nombre de lignes de scène au maximum dans l'aperçu.</summary>
    public const int MaxSceneLines = 200;

    /// <summary>Construit les éléments de l'aperçu depuis l'export préparé.</summary>
    public static ExportPreview Build(PreparedExport prepared)
    {
        // Mêmes index de couleur que le HTML (ordre d'apparition, fonction partagée).
        var colorIndex = ExportNameColors.ByAppearance(prepared.Lines);
        var elements = new List<ExportPreviewElement>();

        // L'en-tête suit les mêmes conditions que HtmlExporter et ne compte pas dans les 200.
        if (prepared.Date is not null)
        {
            if (!string.IsNullOrWhiteSpace(prepared.Title))
                elements.Add(new ExportPreviewElement(ExportPreviewElementKind.Title, prepared.Title, "", null, -1));

            var meta = prepared.Place is null
                ? prepared.Date
                : $"{prepared.Date} — {prepared.Place}";
            elements.Add(new ExportPreviewElement(ExportPreviewElementKind.Meta, meta, "", null, -1));

            if (prepared.Participants.Count > 0)
            {
                elements.Add(new ExportPreviewElement(ExportPreviewElementKind.Participants,
                    $"Participants : {string.Join(", ", prepared.Participants)}", "", null, -1));
            }
        }

        var truncated = prepared.Lines.Count > MaxSceneLines;
        var count = Math.Min(prepared.Lines.Count, MaxSceneLines);
        for (var i = 0; i < count; i++)
            elements.Add(BuildLine(prepared.Lines[i], colorIndex));

        return new ExportPreview(elements, truncated);
    }

    private static ExportPreviewElement BuildLine(PreparedLine line, Dictionary<string, int> colorIndex)
    {
        // Préfixe Journal identique au HTML : « [HH:mm] » puis « [Canal] ».
        var prefix = (line.Time is not null ? $"[{line.Time}] " : "")
            + (line.ChannelLabel is not null ? $"[{line.ChannelLabel}] " : "");

        switch (line.Kind)
        {
            case PreparedLineKind.PlaceChange:
                return new ExportPreviewElement(ExportPreviewElementKind.Place,
                    $"— {line.Text} —", "", null, -1);

            case PreparedLineKind.Speech:
                return WithName(ExportPreviewElementKind.Line,
                    $"{prefix}{line.DisplayName} : {line.Text}", prefix, line.DisplayName, colorIndex);

            case PreparedLineKind.Emote:
                return WithName(ExportPreviewElementKind.Line,
                    $"{prefix}{line.DisplayName}{LineTextPreparer.EmoteSeparator(line.Text)}{line.Text}", prefix, line.DisplayName, colorIndex);

            case PreparedLineKind.Roll:
                return WithName(ExportPreviewElementKind.Quote,
                    $"{prefix}{line.DisplayName} — {line.Text}", prefix, line.DisplayName, colorIndex);

            case PreparedLineKind.Random:
                return new ExportPreviewElement(ExportPreviewElementKind.Quote,
                    $"{prefix}{line.Text}", prefix, null, -1);

            default: // StandardEmote, Plain : texte seul (le nom est dans le texte ou plié).
                return new ExportPreviewElement(ExportPreviewElementKind.Line,
                    $"{prefix}{line.Text}", prefix, null, -1);
        }
    }

    private static ExportPreviewElement WithName(ExportPreviewElementKind kind, string text,
        string prefix, string? name, Dictionary<string, int> colorIndex)
    {
        var index = name is not null && colorIndex.TryGetValue(name, out var raw)
            ? raw % ExportNamePalette.DarkRgb.Count
            : -1;
        return new ExportPreviewElement(kind, text, prefix, name, index);
    }
}
