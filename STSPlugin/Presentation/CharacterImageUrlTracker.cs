using System;
using System.Collections.Generic;

namespace STSPlugin.Presentation;

/// <summary>Repère les changements d'URL de portrait entre deux listes.</summary>
public sealed class CharacterImageUrlTracker
{
    private IReadOnlyDictionary<Guid, string?> _previousUrls =
        new Dictionary<Guid, string?>();

    /// <summary>Met à jour le snapshot et rend les portraits à invalider.</summary>
    /// <param name="currentUrls">URLs actuelles indexées par identifiant de fiche.</param>
    /// <returns>Identifiants dont l'URL a changé ou dont la fiche a été retirée.</returns>
    public IReadOnlyList<Guid> Update(IReadOnlyDictionary<Guid, string?> currentUrls)
    {
        var changed = new List<Guid>();
        foreach (var (id, url) in currentUrls)
        {
            if (_previousUrls.TryGetValue(id, out var previousUrl)
                && !string.Equals(previousUrl, url, StringComparison.Ordinal))
                changed.Add(id);
        }
        foreach (var id in _previousUrls.Keys)
        {
            if (!currentUrls.ContainsKey(id))
                changed.Add(id);
        }

        _previousUrls = new Dictionary<Guid, string?>(currentUrls);
        return changed;
    }
}
