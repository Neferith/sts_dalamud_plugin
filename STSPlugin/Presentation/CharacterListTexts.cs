namespace STSPlugin.Presentation;

/// <summary>Textes de l'onglet Personnages selon la source des fiches.</summary>
public static class CharacterListTexts
{
    /// <summary>Indique d'où viennent les fiches affichées.</summary>
    /// <param name="fromSite">Vrai si les fiches viennent du site.</param>
    /// <param name="username">Nom du compte connecté, ou null.</param>
    /// <returns>« Connecté : {nom} » ou « Fiches de ce PC ».</returns>
    public static string Source(bool fromSite, string? username)
    {
        if (!fromSite)
            return "Fiches de ce PC";

        return string.IsNullOrWhiteSpace(username) ? "Connecté" : $"Connecté : {username}";
    }

    /// <summary>Donne le libellé du bouton de rechargement.</summary>
    /// <param name="fromSite">Vrai si les fiches viennent du site.</param>
    /// <returns>« Synchroniser » ou « Recharger ».</returns>
    public static string ReloadLabel(bool fromSite) => fromSite ? "Synchroniser" : "Recharger";

    /// <summary>Explique la portée d'une suppression.</summary>
    /// <param name="fromSite">Vrai si les fiches viennent du site.</param>
    /// <returns>Le texte de la confirmation.</returns>
    public static string DeleteWarning(bool fromSite)
        => fromSite
            ? "La fiche est aussi supprimée du site. C'est définitif."
            : "C'est définitif.";
}
