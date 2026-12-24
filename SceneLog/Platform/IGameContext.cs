using SceneLog.Domain.Models;
using SceneLog.Players;
using System;
using System.Collections.Generic;

namespace SceneLog.Platform;

/// <summary>
/// Contexte du jeu, sans type Dalamud : lieu courant et en cache, joueur local,
/// joueurs autour et équipe. Tout se lit SUR LE FIL DU JEU. Le lieu en cache est
/// mis à jour au chargement, à la connexion et au changement de zone — jamais à
/// chaque message.
///
/// Service PARTAGÉ : l'interface n'hérite volontairement PAS d'IDisposable — un
/// view model qui le reçoit ne doit pas pouvoir le libérer. Seul le plugin libère
/// l'implémentation (DalamudGameContext garde IDisposable).
/// </summary>
public interface IGameContext
{
    /// <summary>
    /// Lieu courant, lu sur le fil du jeu. Vide si introuvable, jamais d'exception.
    /// </summary>
    string GetCurrentPlace();

    /// <summary>Lieu du jeu en cache (null si inconnu), relu à chaque message capturé.</summary>
    string? CachedPlace { get; }

    /// <summary>Joueur local, pour les comparaisons de personnes. Lu sur le fil du jeu.</summary>
    Speaker GetLocalPlayerSpeaker();

    /// <summary>
    /// Joueurs autour, lus sur le fil du jeu, AU CLIC SEULEMENT. Copies pures,
    /// aucune référence aux objets du jeu conservée.
    /// </summary>
    IReadOnlyList<PlayerCandidate> GetNearbyPlayers();

    /// <summary>Membres de l'équipe, lus sur le fil du jeu, au clic seulement. Copies pures.</summary>
    IReadOnlyList<PlayerCandidate> GetPartyMembers();

    /// <summary>
    /// Déclenché au changement de zone, APRÈS la mise à jour du cache. À la
    /// connexion, le cache est mis à jour SANS événement.
    /// </summary>
    event Action? PlaceChanged;
}
