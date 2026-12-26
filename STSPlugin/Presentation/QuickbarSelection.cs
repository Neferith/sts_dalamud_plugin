using System.Collections.Generic;
using System.Linq;

namespace STSPlugin.Presentation;

/// <summary>Règles des actions cochées. Une sélection vide affiche toutes les actions.</summary>
public static class QuickbarSelection
{
    /// <summary>Indique si une action est affichée.</summary>
    /// <param name="selected">Sélection enregistrée.</param>
    /// <param name="allIds">Identifiants des actions existantes.</param>
    /// <param name="id">Action demandée.</param>
    /// <returns>Vrai si l'action est cochée.</returns>
    public static bool IsSelected(IReadOnlyList<string> selected, IReadOnlyList<string> allIds, string id)
        => Visible(selected, allIds).Contains(id);

    /// <summary>Indique si une case peut changer : la dernière cochée est protégée, sinon tout réapparaîtrait.</summary>
    /// <param name="selected">Sélection enregistrée.</param>
    /// <param name="allIds">Identifiants des actions existantes.</param>
    /// <param name="id">Action demandée.</param>
    /// <returns>Faux seulement pour la dernière case cochée.</returns>
    public static bool CanToggle(IReadOnlyList<string> selected, IReadOnlyList<string> allIds, string id)
    {
        var visible = Visible(selected, allIds);
        return visible.Count > 1 || !visible.Contains(id);
    }

    /// <summary>Coche ou décoche une action.</summary>
    /// <param name="selected">Sélection enregistrée.</param>
    /// <param name="allIds">Identifiants des actions existantes.</param>
    /// <param name="id">Action à changer.</param>
    /// <returns>La sélection à enregistrer, vide si toutes les actions sont cochées.</returns>
    public static List<string> Toggle(IReadOnlyList<string> selected, IReadOnlyList<string> allIds, string id)
    {
        var visible = Visible(selected, allIds);
        if (CanToggle(selected, allIds, id) && !visible.Remove(id))
            visible.Add(id);

        return visible.Count == allIds.Count
            ? []
            : allIds.Where(visible.Contains).ToList();
    }

    /// <summary>Donne les actions affichées, sans les identifiants disparus.</summary>
    /// <param name="selected">Sélection enregistrée.</param>
    /// <param name="allIds">Identifiants des actions existantes.</param>
    /// <returns>Les actions cochées, ou toutes si aucune action cochée n'existe encore.</returns>
    public static HashSet<string> Visible(IReadOnlyList<string> selected, IReadOnlyList<string> allIds)
    {
        var known = allIds.Where(selected.Contains).ToHashSet();
        return known.Count > 0 ? known : allIds.ToHashSet();
    }
}
