using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.ViewModels;

/// <summary>Ligne de la colonne « Enregistrés » (lot 8.2).</summary>
/// <param name="DisplayName">Nom affiché (joueur local : nom + étiquette « (vous) », ou « Vous » si inconnu).</param>
/// <param name="World">Monde affiché en retrait, null s'il est inconnu.</param>
/// <param name="IsLocal">Ligne du joueur local (toujours la première, sans bouton).</param>
/// <param name="CanRemove">Bouton « Retirer » disponible.</param>
/// <param name="Speaker">Personne à retirer, null pour la ligne locale inconnue.</param>
public sealed record EnrolledRow(string DisplayName, string? World, bool IsLocal, bool CanRemove, Speaker? Speaker);

/// <summary>
/// Logique pure des participants (lot 8.2), testable sans ImGui ni Dalamud :
/// lignes de la colonne « Enregistrés » et filtrage des candidats de la colonne
/// « Ajouter ». Aucun type Dalamud.
/// </summary>
public static class ParticipantsModel
{
    /// <summary>
    /// Lignes de la colonne « Enregistrés » : le joueur local TOUJOURS en première
    /// ligne (même absent de la liste, même inconnu hors connexion), compté dans N,
    /// sans bouton de retrait ; puis chaque participant, retirable. Si le joueur
    /// local est dans la liste, il n'est pas dupliqué.
    /// </summary>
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
                continue; // déjà représenté par la première ligne
            rows.Add(new EnrolledRow(participant.Name, participant.World, IsLocal: false, CanRemove: true, participant));
        }

        return rows;
    }

    /// <summary>
    /// Candidats de la source « Ont parlé » : jamais une personne déjà choisie
    /// (comparaison <see cref="Speaker.Matches"/>), recherche sans accents ni casse
    /// sur le nom et le monde (normalisation de <see cref="SceneLibraryFilter"/>).
    /// Requête vide = tous les candidats non choisis.
    /// </summary>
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
