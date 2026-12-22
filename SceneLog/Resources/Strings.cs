namespace SceneLog.Resources;

/// <summary>
/// Libellés affichés par le plugin. Tous les textes visible par le joueur
/// passent par cette classe pour permettre une traduction future.
/// </summary>
public static class Strings
{
    /// <summary>Titre de la fenêtre principale.</summary>
    public const string MainWindowTitle = "SceneLog##scenelog_main";

    /// <summary>Texte affiché dans la fenêtre tant qu'aucune scène n'est en cours.</summary>
    public const string MainWindowPlaceholder = "Aucune scène en cours. \"/scenelog start [titre]\" pour démarrer.";

    /// <summary>Libellé affiché quand la sonde de chat est active.</summary>
    public const string ProbeActive = "Sonde active";

    /// <summary>Libellé affiché quand la sonde de chat est inactive.</summary>
    public const string ProbeInactive = "Sonde inactive";

    /// <summary>Préfixe de l'indicateur DTR en enregistrement (suivi de la durée).</summary>
    public const string DtrRecordingPrefix = "REC ";

    /// <summary>Texte de l'indicateur DTR en pause.</summary>
    public const string DtrPaused = "PAUSE";

    /// <summary>Libellé de l'état « enregistrement ».</summary>
    public const string StateRecording = "Enregistrement";

    /// <summary>Libellé de l'état « pause ».</summary>
    public const string StatePaused = "Pause";

    /// <summary>Libellé du compteur d'entrées.</summary>
    public const string EntriesLabel = "Entrées";

    /// <summary>Aide de la commande /scenelog.</summary>
    public const string CommandHelp = "Ouvre/ferme SceneLog. \"/scenelog start [titre]\" démarre une scène, \"pause\", \"resume\", \"stop\" la pilotent. \"/scenelog probe\" bascule la sonde de chat (temporaire).";
}
