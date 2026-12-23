using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.Players;

/// <summary>
/// Filtrage pur des candidats à l'ajout (équipe, personnages autour) : jamais soi-même,
/// jamais de doublon avec les personnes déjà choisies, recherche par nom, tri.
/// Aucun type Dalamud : testable unitairement.
/// </summary>
public static class PlayerCatalog
{
    /// <summary>
    /// Personnages autour : exclut le joueur local et les personnes déjà choisies,
    /// filtre par la recherche, trie par distance (inconnue en dernier) puis par nom.
    /// </summary>
    public static List<PlayerCandidate> FilterNearby(
        IEnumerable<PlayerCandidate> candidates,
        Speaker local,
        IReadOnlyList<Speaker> chosen,
        string query)
        => Filter(candidates, local, chosen, query)
            .OrderBy(c => c.Distance ?? float.MaxValue)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// Équipe : exclut le joueur local et les personnes déjà choisies,
    /// filtre par la recherche, trie par nom.
    /// </summary>
    public static List<PlayerCandidate> FilterParty(
        IEnumerable<PlayerCandidate> candidates,
        Speaker local,
        IReadOnlyList<Speaker> chosen,
        string query)
        => Filter(candidates, local, chosen, query)
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IEnumerable<PlayerCandidate> Filter(
        IEnumerable<PlayerCandidate> candidates,
        Speaker local,
        IReadOnlyList<Speaker> chosen,
        string query)
    {
        // Recherche sans accents ni casse, sur le nom et le monde (même normalisation
        // que la bibliothèque, lot 8.2).
        var normalized = SceneLibraryFilter.Normalize(query).Trim();
        foreach (var candidate in candidates)
        {
            var speaker = new Speaker(candidate.Name, candidate.World);

            // Jamais soi-même, jamais de doublon avec les personnes déjà choisies.
            if (speaker.Matches(local))
                continue;
            if (chosen.Any(s => s.Matches(speaker)))
                continue;
            if (normalized.Length > 0
                && !SceneLibraryFilter.Normalize(candidate.Name).Contains(normalized, StringComparison.Ordinal)
                && !SceneLibraryFilter.Normalize(candidate.World).Contains(normalized, StringComparison.Ordinal))
                continue;

            yield return candidate;
        }
    }
}
