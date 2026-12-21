namespace SceneLog.Domain.Models;

/// <summary>Choix manuel de visibilité sur une ligne, prime sur le nettoyage automatique.</summary>
public enum EntryOverride
{
    /// <summary>Masquer la ligne.</summary>
    Hide,
    /// <summary>Afficher la ligne avec son texte brut.</summary>
    Show,
}
