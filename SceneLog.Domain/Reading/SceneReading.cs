using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Reading;

/// <summary>
/// Logique pure de la vue lecture : fusion disque et file, construction et recherche
/// des lignes, gestion des résultats périmés. Aucune I/O ni modification des entrées.
/// </summary>
public static class SceneReading
{
    /// <summary>
    /// Fusionne les entrées du disque et de la file, dédupliquées par Id avec priorité
    /// au disque, puis les trie. Lire la file avant le disque évite de perdre une entrée
    /// écrite entre les deux lectures.
    /// </summary>
    public static List<SceneEntry> MergeEntries(IReadOnlyList<SceneEntry> disk, IReadOnlyList<SceneEntry> pending)
    {
        var seen = new HashSet<int>();
        var merged = new List<SceneEntry>(disk.Count + pending.Count);

        foreach (var e in disk)
            if (seen.Add(e.Id))
                merged.Add(e);
        foreach (var e in pending)
            if (seen.Add(e.Id))
                merged.Add(e);

        merged.Sort((a, b) => a.Id.CompareTo(b.Id));
        return merged;
    }

    /// <summary>
    /// Construit les lignes visibles et, si <paramref name="showHidden"/>, insère les
    /// entrées masquées à leur position selon l'Id. Celles-ci reprennent le texte brut
    /// et le nom du locuteur depuis <paramref name="entries"/>, puis l'ensemble est trié.
    /// </summary>
    public static List<SceneDisplayRow> BuildRows(Scene scene, CleanedScene cleaned, IReadOnlyList<SceneEntry> entries, bool showHidden)
    {
        var rows = new List<SceneDisplayRow>(cleaned.Lines.Count + cleaned.Hidden.Count);

        foreach (var line in cleaned.Lines)
        {
            rows.Add(new SceneDisplayRow(
                PositionId: line.SourceIds[0],
                IsHidden: false,
                Reason: null,
                At: line.At,
                Channel: line.Channel,
                DisplayName: line.DisplayName,
                Text: line.Text,
                IsPlaceChange: line.Channel == SceneChannel.PlaceChange,
                SourceIds: line.SourceIds,
                Speaker: line.Speaker,
                IsShortened: line.IsShortened));
        }

        if (showHidden)
        {
            var byId = new Dictionary<int, SceneEntry>();
            foreach (var e in entries)
                byId.TryAdd(e.Id, e);

            foreach (var hidden in cleaned.Hidden)
            {
                if (!byId.TryGetValue(hidden.Id, out var raw))
                    continue;

                rows.Add(new SceneDisplayRow(
                    PositionId: hidden.Id,
                    IsHidden: true,
                    Reason: hidden.Reason,
                    At: raw.At,
                    Channel: raw.Channel,
                    DisplayName: DisplayNameResolver.Resolve(scene, raw.Speaker),
                    Text: raw.Text,
                    IsPlaceChange: raw.Channel == SceneChannel.PlaceChange,
                    SourceIds: [hidden.Id],
                    Speaker: raw.Speaker));
            }
        }

        rows.Sort((a, b) => a.PositionId.CompareTo(b.PositionId));
        return rows;
    }

    /// <summary>Nombre de lignes masquées dans les lignes d'affichage.</summary>
    public static int CountHidden(IReadOnlyList<SceneDisplayRow> rows)
        => rows.Count(r => r.IsHidden);

    /// <summary>
    /// Recherche dans le texte et le nom affiché, sans casse ni accents.
    /// Une requête blanche retourne toutes les lignes.
    /// </summary>
    public static List<SceneDisplayRow> FilterRows(IReadOnlyList<SceneDisplayRow> rows, string? query)
        => FilterRows(rows, query, r => r.Text + " " + r.DisplayName);

    /// <summary>
    /// Recherche dans le texte affiché composé par le sélecteur, alias et préfixes compris.
    /// Sans casse ni accents ; une requête blanche retourne toutes les lignes.
    /// </summary>
    public static List<SceneDisplayRow> FilterRows(
        IReadOnlyList<SceneDisplayRow> rows,
        string? query,
        Func<SceneDisplayRow, string> displayedText)
    {
        var normalized = SceneLibraryFilter.Normalize(query).Trim();
        if (normalized.Length == 0)
            return rows.ToList();

        return rows
            .Where(r => SceneLibraryFilter.Normalize(displayedText(r)).Contains(normalized, StringComparison.Ordinal))
            .ToList();
    }
}
