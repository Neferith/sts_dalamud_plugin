using Sts.Domain;
using System;

namespace STSPlugin.Presentation;

/// <summary>Détermine quand le personnage ou son rang impose une remise à zéro.</summary>
public sealed class SessionResetGuard
{
    private Guid? _lastCharacterId;
    private RankKey? _lastRank;

    /// <summary>Indique si l'identifiant ou le rang change depuis le dernier appel.</summary>
    /// <param name="characterId">Identifiant du personnage actif.</param>
    /// <param name="rank">Rang actuel du personnage.</param>
    /// <param name="engineRank">Rang actuellement appliqué par le moteur.</param>
    /// <returns>True si la session doit être réinitialisée, false sinon.</returns>
    public bool ShouldReset(Guid characterId, RankKey rank, Rank engineRank)
    {
        var shouldReset = _lastCharacterId != characterId
            || _lastRank != rank
            || engineRank != Rank.Get(rank);
        _lastCharacterId = characterId;
        _lastRank = rank;
        return shouldReset;
    }
}
