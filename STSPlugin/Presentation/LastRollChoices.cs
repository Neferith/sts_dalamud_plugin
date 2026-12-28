using System;
using System.Collections.Generic;

namespace STSPlugin.Presentation;

/// <summary>Dernier choix du joueur, par personnage et par action, jusqu'à la fermeture du jeu.</summary>
public sealed class LastRollChoices
{
    private readonly Dictionary<(Guid CharacterId, string ActionId), string> _labels = [];

    /// <summary>Retient un choix.</summary>
    /// <param name="characterId">Personnage qui lance.</param>
    /// <param name="actionId">Action lancée.</param>
    /// <param name="label">Libellé du jet choisi.</param>
    public void Remember(Guid characterId, string actionId, string label) => _labels[(characterId, actionId)] = label;

    /// <summary>Retrouve le dernier choix.</summary>
    /// <param name="characterId">Personnage qui lance.</param>
    /// <param name="actionId">Action à lancer.</param>
    /// <returns>Le libellé du jet, ou null si cette action n'a pas encore été lancée.</returns>
    public string? Find(Guid characterId, string actionId) => _labels.GetValueOrDefault((characterId, actionId));
}
