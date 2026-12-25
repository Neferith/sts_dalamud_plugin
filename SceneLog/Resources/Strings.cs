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

    /// <summary>Préfixe de l'indicateur DTR en enregistrement (suivi de la durée).</summary>
    public const string DtrRecordingPrefix = "REC ";

    /// <summary>Texte de l'indicateur DTR en pause.</summary>
    public const string DtrPaused = "PAUSE";

    /// <summary>Mot « ligne » au singulier (compteurs : « 0 ligne », « 1 ligne »).</summary>
    public const string LineSingular = "ligne";

    /// <summary>Mot « ligne » au pluriel (compteurs : « 2 lignes »).</summary>
    public const string LinePlural = "lignes";

    /// <summary>Mot « message » au singulier (compteurs : « 1 message »).</summary>
    public const string MessageSingular = "message";

    /// <summary>Mot « message » au pluriel (compteurs : « 24 messages »).</summary>
    public const string MessagePlural = "messages";

    /// <summary>Ligne d'une scène interrompue. {0} = titre, {1} = compteur de lignes (« 128 lignes »).</summary>
    public const string InterruptedRowLabel = "Scène interrompue : « {0} », {1}";

    /// <summary>Aide de la commande /scenelog.</summary>
    public const string CommandHelp = "Ouvre/ferme SceneLog. \"/scenelog start [titre]\" démarre une scène, \"pause\", \"resume\", \"stop\" la pilotent, \"config\" ouvre les réglages.";

    /// <summary>Avertissement affiché quand des noms de canaux connus sont absents de XivChatType.</summary>
    public const string UnknownChannelsWarning = "Canaux de chat inconnus de cette version de Dalamud :";

    /// <summary>Libellé du champ titre.</summary>
    public const string TitleLabel = "Titre";

    /// <summary>Libellé du champ lieu.</summary>
    public const string PlaceLabel = "Lieu";

    /// <summary>Bouton pause.</summary>
    public const string PauseButton = "Pause";

    /// <summary>Bouton reprendre.</summary>
    public const string ResumeButton = "Reprendre";

    /// <summary>Bouton arrêter.</summary>
    public const string StopButton = "Arrêter";

    /// <summary>Bouton terminer (scène interrompue).</summary>
    public const string FinishButton = "Terminer";

    /// <summary>Case à cocher d'inclusion du tampon. {0} = minutes, {1} = compteur de messages (« 1 message », « 24 messages »).</summary>
    public const string IncludeRecentLabel = "J'ai oublié de démarrer : reprendre les {0} dernières minutes ({1})";

    /// <summary>Texte d'aide affiché dans le champ de recherche de la bibliothèque.</summary>
    public const string SearchHint = "Rechercher un titre, un lieu, un participant";

    /// <summary>Bouton de rechargement de la bibliothèque.</summary>
    public const string RefreshButton = "Actualiser";

    /// <summary>Preset de dates : tout.</summary>
    public const string PresetAll = "Tout";

    /// <summary>Preset de dates : 7 derniers jours.</summary>
    public const string Preset7Days = "7 derniers jours";

    /// <summary>Preset de dates : 30 derniers jours.</summary>
    public const string Preset30Days = "30 derniers jours";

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

    /// <summary>Onglet des réglages.</summary>
    public const string TabSettings = "Réglages";

    /// <summary>En-tête des réglages de canaux.</summary>
    public const string SettingsChannelsHeader = "Canaux enregistrés";

    /// <summary>Sous-titre du groupe de canaux « autour de vous ».</summary>
    public const string GroupAroundLabel = "Autour de vous";

    /// <summary>Sous-titre du groupe de canaux de groupe.</summary>
    public const string GroupGroupsLabel = "Groupes";

    /// <summary>Sous-titre du groupe de canaux privés (remplace l'ancien avertissement tells).</summary>
    public const string GroupPrivateLabel = "Privé : ces messages peuvent être confidentiels";

    /// <summary>Libellé court du canal Linkshell dans les réglages.</summary>
    public const string LinkshellShortLabel = "Linkshell";

    /// <summary>Libellé court du canal inter-serveurs dans les réglages.</summary>
    public const string CrossLinkshellShortLabel = "Inter-serveurs";

    /// <summary>Titre de la section de rattrapage du tampon.</summary>
    public const string BufferSectionTitle = "Rattrapage en cas d'oubli";

    /// <summary>Note sous le réglage du tampon.</summary>
    public const string BufferHintLabel = "Permet de reprendre le début d'une scène si vous démarrez en retard. 0 pour désactiver. Réduire la durée efface les messages les plus anciens.";

    /// <summary>En-tête des options de nettoyage.</summary>
    public const string CleaningHeader = "Nettoyage des nouvelles scènes";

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

    /// <summary>Libellé du choix « qui enregistrer » (remplace le combo, lot 8.2).</summary>
    public const string WhoRecordLabel = "Qui enregistrer ?";

    /// <summary>Mode : tout le monde est enregistré.</summary>
    public const string ModeEveryoneLabel = "Tout le monde";

    /// <summary>Mode : seuls les participants choisis (et le joueur local) sont enregistrés.</summary>
    public const string ModeSelectedLabel = "Seulement les participants choisis";

    /// <summary>Ligne du joueur local quand son nom est inconnu (hors connexion).</summary>
    public const string LocalPlayerUnknownLabel = "Vous";

    /// <summary>En-tête de la colonne des participants enregistrés. {0} = nombre de lignes.</summary>
    public const string EnrolledHeader = "Enregistrés ({0})";

    /// <summary>Pied de la colonne des participants enregistrés.</summary>
    public const string EnrolledFooterHint = "Les autres messages ne sont pas gardés.";

    /// <summary>En-tête de la colonne d'ajout de participants.</summary>
    public const string AddColumnHeader = "Ajouter";

    /// <summary>Source de candidats : personnes ayant parlé.</summary>
    public const string SourceSpokenLabel = "Ont parlé";

    /// <summary>Source de candidats : personnages autour.</summary>
    public const string SourceNearbyLabel = "Autour";

    /// <summary>Source de candidats : membres de l'équipe.</summary>
    public const string SourcePartyLabel = "Équipe";

    /// <summary>Aide affichée dans le champ de recherche des candidats.</summary>
    public const string CandidateSearchHint = "Rechercher un participant";

    /// <summary>Bouton d'ajout d'un participant.</summary>
    public const string AddButton = "Ajouter";

    /// <summary>Bouton de retrait d'un participant.</summary>
    public const string RemoveButton = "Retirer";

    /// <summary>Mention sous la source « Ont parlé » pendant une scène.</summary>
    public const string OutOfSelectionHint = "Leurs messages passés ne sont pas récupérables.";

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

    /// <summary>Bascule affichant les lignes masquées, avec leur nombre. {0} = nombre.</summary>
    public const string ShowHiddenCountLabel = "Montrer les lignes masquées ({0})";

    /// <summary>Texte d'aide du champ de recherche de la vue lecture.</summary>
    public const string ReaderSearchHint = "Rechercher";

    /// <summary>Bouton ouvrant/fermant le panneau d'options de la vue lecture.</summary>
    public const string OptionsButton = "Options";

    /// <summary>En-tête de la section personnes et alias du panneau (lot 8.3).</summary>
    public const string PeopleAndAliasesHeader = "Personnes et alias";

    /// <summary>En-tête de la section canaux du panneau (lot 8.3).</summary>
    public const string ReadingChannelsHeader = "Canaux";

    /// <summary>En-tête de la section nettoyage du panneau (lot 8.3).</summary>
    public const string ReadingCleaningHeader = "Nettoyage";

    /// <summary>Pied du panneau d'options (lot 8.3).</summary>
    public const string ReadingOptionsFooter = "Pour cette scène seulement. Rien n'est effacé.";

    /// <summary>Nombre de lignes illisibles du journal. {0} = nombre.</summary>
    public const string IgnoredLinesLabel = "{0} ligne(s) illisible(s) dans le journal";

    /// <summary>Erreur affichée quand la scène lue n'existe plus (supprimée pendant la lecture).</summary>
    public const string SceneNotFoundError = "Cette scène est introuvable : elle a peut-être été supprimée.";

    /// <summary>Texte affiché quand la vue lecture n'a aucune ligne.</summary>
    public const string NoRowsLabel = "Aucune ligne à afficher.";

    /// <summary>Séparateur de changement de lieu. {0} = nom du lieu.</summary>
    public const string PlaceChangeSeparator = "— {0} —";

    /// <summary>Menu contextuel : masquer la ligne.</summary>
    public const string MenuHideLine = "Masquer cette ligne";

    /// <summary>Menu contextuel : afficher la ligne.</summary>
    public const string MenuShowLine = "Afficher cette ligne";

    /// <summary>Menu contextuel : revenir au choix automatique.</summary>
    public const string MenuAutoChoice = "Revenir au choix automatique";

    /// <summary>Menu contextuel : masquer la personne. {0} = nom affiché.</summary>
    public const string MenuHidePersonFormat = "Masquer {0}";

    /// <summary>Menu contextuel : afficher la personne. {0} = nom affiché.</summary>
    public const string MenuShowPersonFormat = "Afficher {0}";

    /// <summary>Menu contextuel : donner un alias à la personne. {0} = nom affiché.</summary>
    public const string MenuAliasPersonFormat = "Donner un alias à {0}";

    /// <summary>Menu contextuel : renommer (bibliothèque, lot 8.1).</summary>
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

    // ---- Export (lots 7.2 et 8.4) ----

    /// <summary>Bouton d'ouverture de la fenêtre d'export.</summary>
    public const string ExportButton = "Exporter";

    /// <summary>Titre de la fenêtre d'export.</summary>
    public const string ExportWindowTitle = "SceneLog — Export";

    /// <summary>Libellé du choix de format.</summary>
    public const string ExportFormatLabel = "Format";

    /// <summary>Libellé du format HTML.</summary>
    public const string ExportFormatHtml = "Page web (HTML)";

    /// <summary>Libellé du format Discord.</summary>
    public const string ExportFormatDiscord = "Discord";

    /// <summary>Libellé du format Markdown.</summary>
    public const string ExportFormatMarkdown = "Markdown";

    /// <summary>Libellé du choix de style.</summary>
    public const string ExportStyleLabel = "Style";

    /// <summary>Libellé du style Récit.</summary>
    public const string ExportStyleNarrative = "Récit";

    /// <summary>Libellé du style Journal.</summary>
    public const string ExportStyleJournal = "Journal, avec les heures";

    /// <summary>Libellé du choix de contenu.</summary>
    public const string ExportContentLabel = "Contenu";

    /// <summary>Case « titre et participants ».</summary>
    public const string ExportHeaderLabel = "Titre et participants";

    /// <summary>Case « monde des personnages ».</summary>
    public const string ExportWorldLabel = "Monde des personnages";

    /// <summary>Message permanent sur les alias et les prénoms.</summary>
    public const string ExportAliasNote = "Les noms complets sont remplacés par les alias. Un prénom écrit dans un message reste visible.";

    /// <summary>Mention au-dessus d'un aperçu Markdown tronqué.</summary>
    public const string ExportPreviewLimited = "Aperçu du début";

    /// <summary>Libellé au-dessus de l'aperçu HTML mis en forme (lot 8.5).</summary>
    public const string ExportPreviewLabel = "Aperçu";

    /// <summary>Libellé au-dessus de l'aperçu HTML tronqué à 200 lignes (lot 8.5).</summary>
    public const string ExportPreviewTruncatedLabel = "Aperçu des 200 premières lignes";

    /// <summary>Message quand aucune ligne n'est visible.</summary>
    public const string ExportNoVisibleLines = "Aucune ligne visible dans cette scène : rien à exporter.";

    /// <summary>Message pendant la génération.</summary>
    public const string ExportGeneratingLabel = "Génération…";

    /// <summary>Au-dessus de la liste des blocs Discord. {0} = « 1 message » / « 6 messages ».</summary>
    public const string ExportBlocksToCopyLabel = "{0} à coller dans l'ordre";

    /// <summary>Pied de fenêtre Discord. {0} = « 2 messages », {1} = « copiés », {2} = total.</summary>
    public const string ExportCopiedCountLabel = "{0} {1} sur {2}";

    /// <summary>Accord singulier du pied Discord.</summary>
    public const string ExportCopiedSingular = "copié";

    /// <summary>Accord pluriel du pied Discord.</summary>
    public const string ExportCopiedPlural = "copiés";

    /// <summary>Marque verte d'un bloc déjà copié.</summary>
    public const string ExportCopiedLabel = "Copié";

    /// <summary>Bouton de copie (bloc Discord, ou tout pour HTML/Markdown).</summary>
    public const string ExportCopyButton = "Copier";

    /// <summary>Bouton de copie d'un bloc déjà copié.</summary>
    public const string ExportRecopyButton = "Recopier";

    /// <summary>Index d'un bloc dans la liste Discord. {0} = index, {1} = total.</summary>
    public const string ExportBlockIndexLabel = "{0} / {1}";

    /// <summary>Bouton d'enregistrement (HTML, Markdown).</summary>
    public const string ExportSaveAsButton = "Enregistrer sous…";

    /// <summary>Bouton d'enregistrement (Discord).</summary>
    public const string ExportSaveTxtButton = "Enregistrer en .txt";

    /// <summary>Message de succès de copie.</summary>
    public const string ExportCopiedMessage = "Copié.";

    /// <summary>Message de succès d'enregistrement. {0} = nom du fichier.</summary>
    public const string ExportSavedFileLabel = "Enregistré : {0}";

    /// <summary>Bande d'écrasement. {0} = nom du fichier.</summary>
    public const string ExportOverwriteBandLabel = "« {0} » existe déjà.";

    /// <summary>Bouton de confirmation d'écrasement.</summary>
    public const string ExportOverwriteConfirm = "Remplacer";

    /// <summary>Bouton d'annulation d'écrasement.</summary>
    public const string ExportOverwriteCancel = "Annuler";

    /// <summary>Titre du dialogue d'enregistrement.</summary>
    public const string ExportDialogTitle = "Enregistrer l'export";

    /// <summary>Erreur quand la scène n'existe plus.</summary>
    public const string ExportSceneDeletedError = "Cette scène n'existe plus : recharge la bibliothèque.";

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

    // ---- Refonte de la fenêtre principale (lot 8.1) ----

    /// <summary>Onglet Enregistrement.</summary>
    public const string TabRecording = "Enregistrement";

    /// <summary>Onglet Bibliothèque.</summary>
    public const string TabLibrary = "Bibliothèque";

    /// <summary>Mention du bandeau quand la scène est en pause.</summary>
    public const string BannerPaused = "En pause";

    /// <summary>Bouton principal de démarrage (rouge foncé, pleine largeur).</summary>
    public const string StartRecordingButton = "Démarrer l'enregistrement";

    /// <summary>En-tête de la dernière scène proposée en bas de l'onglet Enregistrement.</summary>
    public const string LastSceneHeader = "Dernière scène";

    /// <summary>Colonne Date de la table Bibliothèque.</summary>
    public const string ColDate = "Date";

    /// <summary>Colonne Titre de la table Bibliothèque.</summary>
    public const string ColTitle = "Titre";

    /// <summary>Colonne Lieu de la table Bibliothèque.</summary>
    public const string ColPlace = "Lieu";

    /// <summary>Colonne Lignes de la table Bibliothèque.</summary>
    public const string ColLines = "Lignes";

    /// <summary>Colonne Actions de la table Bibliothèque.</summary>
    public const string ColActions = "Actions";

    /// <summary>Infobulle du bouton d'actions « … ».</summary>
    public const string ActionsTooltip = "Actions";

    /// <summary>Titre de la popup de renommage.</summary>
    public const string RenamePopupTitle = "Renommer la scène";

    /// <summary>Motif de blocage : opération en cours.</summary>
    public const string BlockedBusy = "Une opération est en cours…";

    /// <summary>Motif de blocage : scène en cours.</summary>
    public const string BlockedActiveScene = "Cette scène est en cours : arrête-la d'abord.";

    /// <summary>Motif de blocage : entrées en attente d'écriture.</summary>
    public const string BlockedPendingEntries = "Des entrées sont encore en attente d'écriture : réessaie dans un instant.";

    // ---- Messages de stockage et de bibliothèque ----

    /// <summary>Erreur affichée quand l'écriture d'une scène échoue et sera réessayée.</summary>
    public const string SceneWriteRetryError = "Impossible d'écrire la scène sur le disque. Nouvel essai automatique.";

    /// <summary>Refus de supprimer la scène en cours d'enregistrement.</summary>
    public const string SceneDeleteActiveError = "Cette scène est en cours : arrête-la avant de la supprimer.";

    /// <summary>Refus de supprimer une scène dont des entrées attendent leur écriture.</summary>
    public const string SceneDeletePendingError = "Cette scène a encore des entrées en attente d'écriture : réessaye dans quelques secondes.";

    /// <summary>Refus de supprimer un dossier en dehors de la racine des scènes.</summary>
    public const string SceneDeleteOutsideRootError = "Suppression refusée en dehors du dossier des scènes.";

    /// <summary>Raison générique affichée pour un dossier illisible.</summary>
    public const string SceneReadImpossibleError = "SceneLog : lecture impossible.";

    /// <summary>Erreur affichée quand scene.json ne peut pas être lu.</summary>
    public const string SceneJsonUnreadableError = "SceneLog : scene.json illisible.";

    /// <summary>Erreur affichée quand scene.json n'est pas un JSON valide.</summary>
    public const string SceneJsonInvalidError = "SceneLog : scene.json invalide.";

    /// <summary>Erreur affichée quand scene.json ne contient aucune scène.</summary>
    public const string SceneJsonEmptyError = "SceneLog : scene.json vide.";

    /// <summary>Erreur affichée quand l'identifiant de scene.json diffère de celui du dossier.</summary>
    public const string SceneJsonIdMismatchError = "SceneLog : scene.json contient un Id différent de celui du dossier.";

    /// <summary>Erreur affichée pour une version de schéma non supportée. {0} = version lue.</summary>
    public const string SceneSchemaVersionUnsupportedError = "SceneLog : SchemaVersion non supportée ({0}).";

    /// <summary>Erreur affichée quand aucune entrée valide ne permet de reconstruire la scène.</summary>
    public const string SceneReconstructionEmptyError = "SceneLog : impossible de reconstruire la scène : aucune entrée valide dans le journal.";

    /// <summary>Titre donné à une scène reconstruite depuis son journal.</summary>
    public const string RecoveredSceneTitle = "Scène récupérée";

    /// <summary>Ligne d'un dossier illisible. {0} = identifiant, {1} = raison.</summary>
    public const string UnreadableSceneLabel = "Dossier {0} : {1}";
}
