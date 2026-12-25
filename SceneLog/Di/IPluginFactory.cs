using Dalamud.Interface.ImGuiFileDialog;
using SceneLog.Chat;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Export;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Services;
using SceneLog.ViewModels;
using SceneLog.Windows;

namespace SceneLog.Di;

/// <summary>
/// Contrat de la factory du plugin : tout ce que le point d'entrée demande au
/// démarrage. Les implémentations décident de la stratégie (singleton ici).
/// Seul endroit, avec <see cref="MainDiContainer"/>, où l'on fait « new » sur un
/// service, un repository ou un use case.
/// </summary>
public interface IPluginFactory
{
    // --- Stockage et enregistrement ---

    /// <summary>Repository de scènes (même instance à chaque appel).</summary>
    ISceneRepository MakeRepository();

    /// <summary>Liste les scènes depuis le repository.</summary>
    IListScenesUseCase MakeListScenes();

    /// <summary>Enregistreur de scènes (créé au démarrage).</summary>
    SceneRecorder MakeRecorder();

    /// <summary>File d'écriture disque (créée au démarrage, lance sa boucle dans son constructeur).</summary>
    SceneWriter MakeWriter();

    /// <summary>Capture des messages de chat.</summary>
    ChatCaptureService MakeCaptureService();

    // --- Lecture et export ---

    /// <summary>Lecture partagée d'une scène (vue lecture et export).</summary>
    ISceneReader MakeSceneReader();

    /// <summary>Écriture d'un export vers un fichier.</summary>
    ISceneExportWriter MakeExportWriter();

    // --- Use cases ---

    /// <summary>Démarrer une scène.</summary>
    IStartSceneUseCase MakeStartScene();

    /// <summary>Mettre la scène en pause.</summary>
    IPauseSceneUseCase MakePauseScene();

    /// <summary>Reprendre une scène en pause.</summary>
    IResumeSceneUseCase MakeResumeScene();

    /// <summary>Arrêter la scène.</summary>
    IStopSceneUseCase MakeStopScene();

    /// <summary>Appliquer la durée du tampon de messages récents.</summary>
    ISetBufferMinutesUseCase MakeSetBufferMinutes();

    /// <summary>Lister les scènes interrompues.</summary>
    IListInterruptedScenesUseCase MakeListInterruptedScenes();

    /// <summary>Reprendre une scène interrompue.</summary>
    IResumeInterruptedSceneUseCase MakeResumeInterruptedScene();

    /// <summary>Terminer une scène interrompue.</summary>
    IFinishInterruptedSceneUseCase MakeFinishInterruptedScene();

    /// <summary>Renommer une scène (titre et lieu).</summary>
    IRenameSceneUseCase MakeRenameScene();

    /// <summary>Supprimer une scène.</summary>
    IDeleteSceneUseCase MakeDeleteScene();

    /// <summary>Modifier le choix des participants de la scène en cours.</summary>
    IUpdateSceneSelectionUseCase MakeUpdateSceneSelection();

    /// <summary>Modifier les métadonnées de lecture d'une scène.</summary>
    IUpdateSceneReadingUseCase MakeUpdateSceneReading();

    /// <summary>Préparer l'export d'une scène.</summary>
    IPrepareSceneExportUseCase MakePrepareSceneExport();

    // --- Services partagés ---

    /// <summary>Fil du jeu.</summary>
    IMainThread MakeMainThread();

    /// <summary>Journal du plugin.</summary>
    ISceneLogLogger MakeLogger();

    /// <summary>Contexte du jeu (lieu, joueur local, joueurs autour, équipe). Type concret : seul le plugin le libère.</summary>
    DalamudGameContext MakeGameContext();

    /// <summary>Exécution des actions UI et commandes, avec gestion d'erreur unique.</summary>
    IUiOperations MakeUiOperations();

    /// <summary>Navigation entre les fenêtres (à attacher aux fenêtres après leur création).</summary>
    WindowNavigator MakeWindowNavigator();

    /// <summary>Analyse de la commande /scenelog.</summary>
    ChatCommandHandler MakeChatCommandHandler();

    /// <summary>Indicateur de la barre d'infos.</summary>
    DtrIndicator MakeDtrIndicator();

    /// <summary>Dialogue de fichiers (Draw() appelé à chaque image par le plugin).</summary>
    FileDialogManager MakeFileDialogManager();

    /// <summary>Session d'export partagée (choix du joueur, enregistrement).</summary>
    ExportSession MakeExportSession();

    /// <summary>Bibliothèque partagée (chargement et listes).</summary>
    LibraryStore MakeLibraryStore();

    /// <summary>Choix des participants, instance unique.</summary>
    ParticipantsViewModel MakeParticipantsViewModel();

    /// <summary>Formulaire et actions d'enregistrement, instance unique.</summary>
    RecordingViewModel MakeRecordingViewModel();

    /// <summary>Bibliothèque affichée, instance unique.</summary>
    LibraryViewModel MakeLibraryViewModel();

    /// <summary>Réglages, instance unique.</summary>
    SettingsViewModel MakeSettingsViewModel();

    /// <summary>État commun de la fenêtre principale, instance unique.</summary>
    MainViewModel MakeMainViewModel();
}
