namespace SceneLog.Resources;

/// <summary>
/// Libellés affichés par le plugin. Tous les textes visible par le joueur
/// passent par cette classe pour permettre une traduction future.
/// </summary>
public static class Strings
{
    /// <summary>Titre de la fenêtre principale.</summary>
    public const string MainWindowTitle = "SceneLog##scenelog_main";

    /// <summary>Texte affiché dans la fenêtre tant que la bibliothèque n'existe pas.</summary>
    public const string MainWindowPlaceholder = "SceneLog — l'enregistrement de scènes arrive bientôt.";

    /// <summary>Libellé affiché quand la sonde de chat est active.</summary>
    public const string ProbeActive = "Sonde active";

    /// <summary>Libellé affiché quand la sonde de chat est inactive.</summary>
    public const string ProbeInactive = "Sonde inactive";

    /// <summary>Aide de la commande /scenelog.</summary>
    public const string CommandHelp = "Ouvre/ferme SceneLog. \"/scenelog probe\" bascule la sonde de chat (temporaire).";
}
