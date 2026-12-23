using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Reading;

/// <summary>
/// Logique pure de la vue lecture (lot 6.1) : fusion disque + file d'écriture,
/// construction des lignes d'affichage (insertion des masquées selon l'Id),
/// recherche normalisée, résultat périmé. Aucune I/O, aucune modification des entrées.
/// </summary>
public static class SceneReading
{
    /// <summary>
    /// Fusionne les entrées du disque et celles de la file d'écriture (PeekPending),
    /// dédupliquées par Id — le disque fait foi — et triées par Id. Lire la file AVANT
    /// le disque garantit qu'une entrée écrite entre les deux lectures n'est pas perdue.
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
    /// Construit les lignes d'affichage : les lignes visibles du nettoyage, plus — si
    /// <paramref name="showHidden"/> — les entrées masquées insérées À LEUR PLACE selon
    /// l'Id (texte brut et nom du locuteur — alias compris via
    /// <see cref="DisplayNameResolver"/> — relus dans <paramref name="entries"/>).
    /// Tri final par PositionId.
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
                Speaker: line.Speaker));
        }

        if (showHidden)
        {
            // Dictionnaire par Id : pas de recherche linéaire par ligne masquée.
            var byId = new Dictionary<int, SceneEntry>();
            foreach (var e in entries)
                byId.TryAdd(e.Id, e);

            foreach (var hidden in cleaned.Hidden)
            {
                if (!byId.TryGetValue(hidden.Id, out var raw))
                    continue; // défensif : une masquée sans entrée brute est ignorée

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

    /// <summary>Nombre de lignes masquées dans les lignes d'affichage (compteur du panneau, lot 8.3).</summary>
    public static int CountHidden(IReadOnlyList<SceneDisplayRow> rows)
        => rows.Count(r => r.IsHidden);

    /// <summary>
    /// Recherche dans la scène (texte et nom affiché), sans casse ni accents :
    /// réutilise <see cref="SceneLibraryFilter.Normalize"/>. Requête blanche = tout.
    /// </summary>
    public static List<SceneDisplayRow> FilterRows(IReadOnlyList<SceneDisplayRow> rows, string? query)
        => FilterRows(rows, query, r => r.Text + " " + r.DisplayName);

    /// <summary>
    /// Recherche dans le texte AFFICHÉ (retouche 8.3) : le sélecteur compose ce que le
    /// joueur voit (alias compris, préfixes pliés) — la recherche doit trouver ce qui
    /// est à l'écran, pas le texte brut. Sans casse ni accents ; requête blanche = tout.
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
