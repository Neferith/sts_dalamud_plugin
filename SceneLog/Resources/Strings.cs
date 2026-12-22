namespace SceneLog.Resources;

using SceneLog.Domain.Models;
using System.Collections.Generic;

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

    /// <summary>Unité du nombre de lignes d'une scène dans la liste.</summary>
    public const string LinesLabel = "ligne(s)";

    /// <summary>Aide de la commande /scenelog.</summary>
    public const string CommandHelp = "Ouvre/ferme SceneLog. \"/scenelog start [titre]\" démarre une scène, \"pause\", \"resume\", \"stop\" la pilotent, \"config\" ouvre les réglages.";

    /// <summary>Avertissement affiché quand des noms de canaux connus sont absents de XivChatType.</summary>
    public const string UnknownChannelsWarning = "Canaux de chat inconnus de cette version de Dalamud :";

    /// <summary>Titre de la section enregistrement.</summary>
    public const string SectionRecording = "Enregistrement";

    /// <summary>Titre de la section des scènes interrompues.</summary>
    public const string SectionInterrupted = "Scènes interrompues";

    /// <summary>Titre de la section bibliothèque.</summary>
    public const string SectionLibrary = "Bibliothèque";

    /// <summary>Libellé du champ titre.</summary>
    public const string TitleLabel = "Titre";

    /// <summary>Libellé du champ lieu.</summary>
    public const string PlaceLabel = "Lieu";

    /// <summary>Bouton démarrer.</summary>
    public const string StartButton = "Démarrer";

    /// <summary>Bouton pause.</summary>
    public const string PauseButton = "Pause";

    /// <summary>Bouton reprendre.</summary>
    public const string ResumeButton = "Reprendre";

    /// <summary>Bouton arrêter.</summary>
    public const string StopButton = "Arrêter";

    /// <summary>Bouton terminer (scène interrompue).</summary>
    public const string FinishButton = "Terminer";

    /// <summary>Case à cocher d'inclusion du tampon. {0} = minutes, {1} = nombre de messages.</summary>
    public const string IncludeRecentLabel = "Inclure les {0} dernières minutes ({1} message(s) en tampon)";

    /// <summary>Libellé du champ de recherche.</summary>
    public const string SearchLabel = "Recherche";

    /// <summary>Bouton de rechargement de la bibliothèque.</summary>
    public const string RefreshButton = "Actualiser";

    /// <summary>Libellé du filtre par dates.</summary>
    public const string DateFilterLabel = "Dates";

    /// <summary>Preset de dates : tout.</summary>
    public const string PresetAll = "Tout";

    /// <summary>Preset de dates : 7 derniers jours.</summary>
    public const string Preset7Days = "7 derniers jours";

    /// <summary>Preset de dates : 30 derniers jours.</summary>
    public const string Preset30Days = "30 derniers jours";

    /// <summary>Bouton renommer.</summary>
    public const string RenameButton = "Renommer";

    /// <summary>Bouton supprimer.</summary>
    public const string DeleteButton = "Supprimer";

    /// <summary>Bouton valider.</summary>
    public const string ValidateButton = "Valider";

    /// <summary>Bouton annuler.</summary>
    public const string CancelButton = "Annuler";

    /// <summary>Bouton confirmer.</summary>
    public const string ConfirmButton = "Confirmer";

    /// <summary>Titre de la modale de confirmation de suppression.</summary>
    public const string DeleteConfirmTitle = "Supprimer la scène";

    /// <summary>Texte de la modale de confirmation. {0} = titre de la scène.</summary>
    public const string DeleteConfirmText = "Supprimer définitivement « {0} » et toutes ses lignes ?";

    /// <summary>En-tête des dossiers illisibles.</summary>
    public const string UnreadableHeader = "Dossiers illisibles (aucune action possible) :";

    /// <summary>Texte affiché pendant le chargement de la bibliothèque.</summary>
    public const string LoadingLabel = "Chargement…";

    /// <summary>Texte affiché quand la bibliothèque est vide.</summary>
    public const string NoScenesLabel = "Aucune scène.";

    /// <summary>Texte affiché quand aucune scène n'est interrompue.</summary>
    public const string NoInterruptedLabel = "Aucune scène interrompue.";

    /// <summary>Onglet des scènes.</summary>
    public const string TabScenes = "Scènes";

    /// <summary>Onglet des réglages.</summary>
    public const string TabSettings = "Réglages";

    /// <summary>En-tête des réglages de canaux.</summary>
    public const string SettingsChannelsHeader = "Canaux capturés";

    /// <summary>Avertissement affiché quand les tells sont activés.</summary>
    public const string TellsWarning = "Attention : les chuchotements (tells) peuvent contenir des conversations privées.";

    /// <summary>Libellé du réglage de durée du tampon.</summary>
    public const string BufferMinutesLabel = "Durée du tampon (minutes)";

    /// <summary>Note sous le réglage du tampon.</summary>
    public const string BufferHintLabel = "Réduire la durée efface les messages les plus anciens du tampon.";

    /// <summary>En-tête des options de nettoyage.</summary>
    public const string CleaningHeader = "Options de nettoyage (nouvelles scènes seulement)";

    /// <summary>Option : garder les jets.</summary>
    public const string KeepRollsLabel = "Garder les jets";

    /// <summary>Option : masquer les messages entre parenthèses simples.</summary>
    public const string CleanSimpleParenthesesLabel = "Masquer les messages entièrement entre parenthèses";

    /// <summary>Ligne d'introduction du rappel de première scène.</summary>
    public const string ReminderIntroLabel = "Pense à prévenir les autres joueurs que tu enregistres. Tu peux copier cette phrase :";

    /// <summary>Phrase du rappel de première scène (copiée telle quelle dans le presse-papiers).</summary>
    public const string ReminderText = "(Je garde une trace écrite de la scène. Dites-moi si vous préférez ne pas y figurer.)";

    /// <summary>Bouton copier du rappel.</summary>
    public const string ReminderCopyButton = "Copier";

    /// <summary>Bouton fermer du rappel (note le rappel comme vu).</summary>
    public const string ReminderCloseButton = "Fermer";

    /// <summary>En-tête du choix des participants (capture, lot 5.3).</summary>
    public const string ParticipantsHeader = "Participants enregistrés";

    /// <summary>Libellé du combo de mode de participants.</summary>
    public const string ParticipantsComboLabel = "Participants";

    /// <summary>Mode : tout le monde est enregistré.</summary>
    public const string ModeEveryoneLabel = "Tout le monde";

    /// <summary>Mode : seuls les participants choisis (et le joueur local) sont enregistrés.</summary>
    public const string ModeSelectedLabel = "Participants choisis";

    /// <summary>Avertissement : démarrer en Selected avec une liste vide.</summary>
    public const string OnlyLocalHint = "Liste vide : seul le joueur local sera enregistré.";

    /// <summary>Bouton d'ajout d'un participant.</summary>
    public const string AddButton = "Ajouter";

    /// <summary>Bouton de retrait d'un participant.</summary>
    public const string RemoveButton = "Retirer";

    /// <summary>Bouton affichant les membres de l'équipe (lecture au clic).</summary>
    public const string PartyCandidatesButton = "Équipe";

    /// <summary>Bouton affichant les personnages autour (lecture au clic).</summary>
    public const string NearbyCandidatesButton = "Personnages autour";

    /// <summary>En-tête des personnes ayant parlé hors sélection.</summary>
    public const string OutOfSelectionHeader = "Ont parlé hors sélection";

    /// <summary>En-tête des personnes ayant parlé récemment (tampon, avant démarrage).</summary>
    public const string RecentSpeakersHeader = "Ont parlé récemment";

    /// <summary>Mention sous la liste des personnes ayant parlé hors sélection.</summary>
    public const string OutOfSelectionHint = "Leurs messages précédents ne sont pas récupérables.";

    /// <summary>Texte affiché quand aucun candidat n'est à afficher.</summary>
    public const string NoCandidateLabel = "Personne à ajouter.";

    /// <summary>Étiquette apposée au joueur local dans les listes.</summary>
    public const string LocalPlayerTag = "(vous)";

    /// <summary>Titre de la vue lecture (identifiant ImGui fixe, une seule fenêtre).</summary>
    public const string SceneReaderTitle = "Lecture de scène###scenelog_reader";

    /// <summary>Bouton ouvrant la vue lecture d'une scène.</summary>
    public const string ReadButton = "Lire";

    /// <summary>Étiquette indiquant que la scène lue est en cours d'enregistrement.</summary>
    public const string CurrentSceneTag = "(en cours)";

    /// <summary>Bascule affichant les lignes masquées (grisées).</summary>
    public const string ShowHiddenLabel = "Afficher les lignes masquées";

    /// <summary>Nombre de lignes illisibles du journal. {0} = nombre.</summary>
    public const string IgnoredLinesLabel = "{0} ligne(s) illisible(s) dans le journal";

    /// <summary>Erreur affichée quand la scène lue n'existe plus (supprimée pendant la lecture).</summary>
    public const string SceneNotFoundError = "Cette scène est introuvable : elle a peut-être été supprimée.";

    /// <summary>Texte affiché quand la vue lecture n'a aucune ligne.</summary>
    public const string NoRowsLabel = "Aucune ligne à afficher.";

    /// <summary>Séparateur de changement de lieu. {0} = nom du lieu.</summary>
    public const string PlaceChangeSeparator = "— {0} —";

    /// <summary>En-tête du panneau repliable des options de lecture (lot 6.2).</summary>
    public const string ReadingOptionsHeader = "Options de lecture";

    /// <summary>Rappel : les options de lecture ne concernent que cette scène.</summary>
    public const string ReadingOptionsHint = "Ces réglages ne concernent que cette scène, pas les réglages par défaut.";

    /// <summary>En-tête des personnes AFFICHÉES (case cochée = affichée).</summary>
    public const string DisplayedSpeakersHeader = "Personnes affichées";

    /// <summary>Précision : décocher masque à la lecture seulement, les messages restent enregistrés.</summary>
    public const string DisplayedSpeakersHint = "Décocher masque la personne à la lecture seulement : ses messages restent enregistrés. À ne pas confondre avec les participants enregistrés (capture).";

    /// <summary>En-tête des alias (validation par Entrée).</summary>
    public const string AliasesHeader = "Alias (Entrée pour valider, vide = retirer)";

    /// <summary>En-tête des canaux AFFICHÉS (case cochée = affiché).</summary>
    public const string DisplayedChannelsHeader = "Canaux affichés";

    /// <summary>Menu contextuel : masquer la ligne.</summary>
    public const string MenuHideLine = "Masquer cette ligne";

    /// <summary>Menu contextuel : afficher la ligne.</summary>
    public const string MenuShowLine = "Afficher cette ligne";

    /// <summary>Menu contextuel : revenir au choix automatique.</summary>
    public const string MenuAutoChoice = "Revenir au choix automatique";

    /// <summary>Menu contextuel : masquer la personne.</summary>
    public const string MenuHidePerson = "Masquer cette personne";

    /// <summary>Menu contextuel : renommer (alias).</summary>
    public const string MenuRename = "Renommer";

    /// <summary>Titre de la popup de renommage.</summary>
    public const string RenameAliasTitle = "Renommer (alias, vide = retirer)";

    /// <summary>Libellé du champ alias.</summary>
    public const string AliasLabel = "Alias";

    /// <summary>Raison d'un masquage, en français, pour la vue lecture.</summary>
    public static string HiddenReasonLabel(Domain.Cleaning.HiddenReason reason) => reason switch
    {
        Domain.Cleaning.HiddenReason.Manual => "masqué manuellement",
        Domain.Cleaning.HiddenReason.ExcludedSpeaker => "participant exclu",
        Domain.Cleaning.HiddenReason.ExcludedChannel => "canal masqué",
        Domain.Cleaning.HiddenReason.OutOfCharacter => "hors personnage (HRP)",
        Domain.Cleaning.HiddenReason.RollsDisabled => "jet masqué (option désactivée)",
        Domain.Cleaning.HiddenReason.OrphanPlaceChange => "lieu sans ligne visible après",
        Domain.Cleaning.HiddenReason.DuplicatePlaceChange => "lieu déjà affiché",
        _ => reason.ToString(),
    };

    /// <summary>Libellé français d'un canal pour les réglages.</summary>
    public static string ChannelLabel(SceneChannel channel) => channel switch
    {
        SceneChannel.Say => "Dire",
        SceneChannel.Emote => "Émote",
        SceneChannel.StandardEmote => "Émote standard",
        SceneChannel.Yell => "Crier",
        SceneChannel.Shout => "Hurler",
        SceneChannel.Party => "Équipe",
        SceneChannel.Alliance => "Alliance",
        SceneChannel.FreeCompany => "Compagnie libre",
        SceneChannel.Linkshell => "Linkshell (1 à 8)",
        SceneChannel.CrossLinkshell => "Linkshell inter-serveurs (1 à 8)",
        SceneChannel.TellIncoming => "Chuchotement reçu",
        SceneChannel.TellOutgoing => "Chuchotement envoyé",
        SceneChannel.Random => "Jet de dés",
        SceneChannel.PlaceChange => "Changement de lieu",
        _ => channel.ToString(),
    };

    // ---- Export (lot 7.2) ----

    /// <summary>Bouton d'ouverture de la fenêtre d'export.</summary>
    public const string ExportButton = "Exporter";

    /// <summary>Titre de la fenêtre d'export.</summary>
    public const string ExportWindowTitle = "SceneLog — Export";

    /// <summary>Libellé du choix de format.</summary>
    public const string ExportFormatLabel = "Format :";

    /// <summary>Libellé du format Markdown.</summary>
    public const string ExportFormatMarkdown = "Markdown";

    /// <summary>Libellé du format HTML.</summary>
    public const string ExportFormatHtml = "HTML";

    /// <summary>Libellé du format Discord.</summary>
    public const string ExportFormatDiscord = "Discord";

    /// <summary>Libellé du choix de style.</summary>
    public const string ExportStyleLabel = "Style :";

    /// <summary>Libellé du style Récit.</summary>
    public const string ExportStyleNarrative = "Récit";

    /// <summary>Libellé du style Journal.</summary>
    public const string ExportStyleJournal = "Journal";

    /// <summary>Case « avec en-tête ».</summary>
    public const string ExportHeaderLabel = "Avec en-tête";

    /// <summary>Case « avec le monde ».</summary>
    public const string ExportWorldLabel = "Avec le monde";

    /// <summary>Message permanent sur les alias et les prénoms.</summary>
    public const string ExportAliasNote = "Les alias remplacent les noms complets, mais un prénom ou un surnom écrit par un joueur reste tel quel.";

    /// <summary>Mention d'aperçu tronqué.</summary>
    public const string ExportPreviewLimited = "Aperçu limité aux 200 premières lignes.";

    /// <summary>Mention pour l'aperçu HTML (version Markdown).</summary>
    public const string ExportHtmlPreviewNote = "Aperçu en Markdown : la mise en page se voit dans le navigateur.";

    /// <summary>Message quand aucune ligne n'est visible.</summary>
    public const string ExportNoVisibleLines = "Aucune ligne visible dans cette scène : rien à exporter.";

    /// <summary>Bouton d'enregistrement.</summary>
    public const string ExportSaveButton = "Enregistrer…";

    /// <summary>Bouton « copier tout » (Markdown, HTML).</summary>
    public const string ExportCopyAllButton = "Copier tout";

    /// <summary>Marque d'un bloc Discord déjà copié.</summary>
    public const string ExportCopiedMark = "✓";

    /// <summary>Message de succès de copie.</summary>
    public const string ExportCopiedMessage = "Copié.";

    /// <summary>Message de succès d'enregistrement.</summary>
    public const string ExportSavedMessage = "Fichier enregistré.";

    /// <summary>Message pendant la génération.</summary>
    public const string ExportGeneratingLabel = "Génération…";

    /// <summary>Titre de la confirmation d'écrasement.</summary>
    public const string ExportOverwriteTitle = "Ce fichier existe déjà. L'écraser ?";

    /// <summary>Bouton de confirmation d'écrasement.</summary>
    public const string ExportOverwriteConfirm = "Écraser";

    /// <summary>Bouton d'annulation d'écrasement.</summary>
    public const string ExportOverwriteCancel = "Annuler";

    /// <summary>Titre du dialogue d'enregistrement.</summary>
    public const string ExportDialogTitle = "Enregistrer l'export";

    /// <summary>Erreur quand la scène n'existe plus.</summary>
    public const string ExportSceneDeletedError = "Cette scène n'existe plus : recharge la bibliothèque.";

    /// <summary>Libellé d'un bouton de copie de bloc Discord. {0} = index, {1} = total.</summary>
    public static string ExportCopyBlockLabel(int index, int total) => $"Copier {index}/{total}";

    /// <summary>
    /// Libellés courts des canaux, propres à l'export (lot 7.1) : « Linkshell »,
    /// pas « Linkshell (1 à 8) ». PlaceChange n'y figure jamais.
    /// </summary>
    public static readonly IReadOnlyDictionary<SceneChannel, string> ExportChannelLabels =
        new Dictionary<SceneChannel, string>
        {
            [SceneChannel.Say] = "Dire",
            [SceneChannel.Emote] = "Émote",
            [SceneChannel.StandardEmote] = "Émote std",
            [SceneChannel.Yell] = "Crier",
            [SceneChannel.Shout] = "Hurler",
            [SceneChannel.Party] = "Équipe",
            [SceneChannel.Alliance] = "Alliance",
            [SceneChannel.FreeCompany] = "CL",
            [SceneChannel.Linkshell] = "Linkshell",
            [SceneChannel.CrossLinkshell] = "Linkshell inter",
            [SceneChannel.TellIncoming] = "Chuchotement reçu",
            [SceneChannel.TellOutgoing] = "Chuchotement envoyé",
            [SceneChannel.Random] = "Dé",
        };
}
