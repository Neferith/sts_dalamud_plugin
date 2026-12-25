using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.ViewModels;

/// <summary>Ligne de la colonne « Enregistrés ».</summary>
public sealed record EnrolledRow(string DisplayName, string? World, bool IsLocal, bool CanRemove, Speaker? Speaker);

/// <summary>Construit les lignes des participants et filtre les candidats, sans ImGui ni Dalamud.</summary>
public static class ParticipantsModel
{
    /// <summary>Place toujours le joueur local en première ligne, sans retrait ni doublon, puis les participants retirables.</summary>
    public static IReadOnlyList<EnrolledRow> BuildEnrolledRows(IReadOnlyList<Speaker> participants, Speaker? local)
    {
        var rows = new List<EnrolledRow>();
        var known = local is not null && !string.IsNullOrEmpty(local.Name);

        rows.Add(known
            ? new EnrolledRow($"{local!.Name} {Strings.LocalPlayerTag}", local.World, IsLocal: true, CanRemove: false, local)
            : new EnrolledRow(Strings.LocalPlayerUnknownLabel, null, IsLocal: true, CanRemove: false, null));

        foreach (var participant in participants)
        {
            if (known && participant.Matches(local))
                continue;
            rows.Add(new EnrolledRow(participant.Name, participant.World, IsLocal: false, CanRemove: true, participant));
        }

        return rows;
    }

    /// <summary>Exclut les personnes choisies et filtre sans accents ni casse sur le nom et le monde.</summary>
    public static IReadOnlyList<Speaker> FilterSpokenCandidates(
        IReadOnlyList<Speaker> candidates,
        IReadOnlyList<Speaker> chosen,
        string query)
    {
        var normalized = SceneLibraryFilter.Normalize(query).Trim();

        return candidates
            .Where(c => !chosen.Any(s => s.Matches(c)))
            .Where(c => normalized.Length == 0
                || SceneLibraryFilter.Normalize(c.Name).Contains(normalized, StringComparison.Ordinal)
                || SceneLibraryFilter.Normalize(c.World).Contains(normalized, StringComparison.Ordinal))
            .ToList();
    }
}
