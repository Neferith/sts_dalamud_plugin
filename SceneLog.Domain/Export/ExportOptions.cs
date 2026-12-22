namespace SceneLog.Domain.Export;

/// <summary>Style d'export (lot 7.1) : récit ou journal horodaté.</summary>
public enum ExportStyle
{
    /// <summary>Récit : pas d'heure ni de canal.</summary>
    Narrative,
    /// <summary>Journal : « [21:43] » en tête et le canal s'il n'est ni Say ni Emote.</summary>
    Journal,
}

/// <summary>Options d'export (lot 7.1).</summary>
/// <param name="Style">Récit ou journal.</param>
/// <param name="IncludeHeader">Inclure l'en-tête (titre, date, lieu, participants).</param>
/// <param name="IncludeWorld">Afficher le monde dans les noms (jamais pour un alias).</param>
public sealed record ExportOptions(ExportStyle Style, bool IncludeHeader, bool IncludeWorld);
