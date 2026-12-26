namespace STSPlugin.Presentation;

/// <summary>Rôle d'un texte, traduit en couleur par la vue.</summary>
public enum TextTone
{
    /// <summary>Texte principal.</summary>
    Normal,

    /// <summary>Titre de section ou libellé.</summary>
    Label,

    /// <summary>Aide ou valeur secondaire.</summary>
    Muted,

    /// <summary>Réussite ou état actif.</summary>
    Success,

    /// <summary>Attente ou point d'attention.</summary>
    Warning,

    /// <summary>Échec ou erreur.</summary>
    Error,
}
