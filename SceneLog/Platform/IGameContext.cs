using SceneLog.Domain.Models;
using SceneLog.Players;
using System;
using System.Collections.Generic;

namespace SceneLog.Platform;

/// <summary>Contexte du jeu lu sur le fil du jeu, avec lieu en cache et copies pures des joueurs.</summary>
/// <remarks>Service partagé : seul le plugin libère l'implémentation. Le cache change aux connexions et changements de zone, pas à chaque message.</remarks>
public interface IGameContext
{
    /// <summary>Lieu courant lu sur le fil du jeu, vide si introuvable.</summary>
    string GetCurrentPlace();

    /// <summary>Lieu en cache, null si inconnu.</summary>
    string? CachedPlace { get; }

    /// <summary>Joueur local lu sur le fil du jeu pour les comparaisons de personnes.</summary>
    Speaker GetLocalPlayerSpeaker();

    /// <summary>Joueurs autour lus au clic sur le fil du jeu, sans référence conservée aux objets du jeu.</summary>
    IReadOnlyList<PlayerCandidate> GetNearbyPlayers();

    /// <summary>Membres de l'équipe lus au clic, sous forme de copies pures.</summary>
    IReadOnlyList<PlayerCandidate> GetPartyMembers();

    /// <summary>Déclenché après la mise à jour du cache lors d'un changement de zone, pas à la connexion.</summary>
    event Action? PlaceChanged;
}
