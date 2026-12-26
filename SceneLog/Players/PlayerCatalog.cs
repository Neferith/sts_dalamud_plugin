using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.Players;

/// <summary>Filtre les candidats sans doublon ni joueur local, avec recherche et tri purs.</summary>
public static class PlayerCatalog
{
    /// <summary>Filtre les personnages autour et les trie par distance, puis par nom.</summary>
    public static List<PlayerCandidate> FilterNearby(
        IEnumerable<PlayerCandidate> candidates,
        Speaker local,
        IReadOnlyList<Speaker> chosen,
        string query)
        => Filter(candidates, local, chosen, query)
            .OrderBy(c => c.Distance ?? float.MaxValue)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Filtre les membres de l'équipe et les trie par nom.</summary>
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
        // Recherche sans accents ni casse sur le nom et le monde.
        var normalized = SceneLibraryFilter.Normalize(query).Trim();
        foreach (var candidate in candidates)
        {
            var speaker = new Speaker(candidate.Name, candidate.World);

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
