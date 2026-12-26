using System;
using System.Collections.Generic;
using System.Linq;

namespace STSPlugin.Presentation;

/// <summary>Décide quand oublier le personnage actif.</summary>
public static class ActiveCharacterRules
{
    /// <summary>Indique si le personnage actif doit être oublié après un chargement réussi.</summary>
    /// <param name="activeId">Personnage actif enregistré, ou null.</param>
    /// <param name="loadedIds">Fiches chargées.</param>
    /// <param name="isFallback">Vrai si ces fiches remplacent celles du site, après une connexion ratée.</param>
    /// <returns>Vrai seulement si la liste demandée ne contient plus la fiche.</returns>
    public static bool ShouldForget(Guid? activeId, IReadOnlyCollection<Guid> loadedIds, bool isFallback)
        => !isFallback && activeId is { } id && !loadedIds.Contains(id);
}
