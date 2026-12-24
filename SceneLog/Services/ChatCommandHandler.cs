using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using System;

namespace SceneLog.Services;

/// <summary>
/// Analyse la commande /scenelog (start, pause, resume, stop, config, sans
/// argument) et la traduit en appels aux use cases. Reçoit ses dépendances une par
/// une — aucun type Dalamud. L'enregistrement auprès d'ICommandManager reste dans
/// le plugin. Le rechargement de la bibliothèque et le rappel de première scène
/// passent par les événements <see cref="SceneStarted"/> et <see cref="SceneStopped"/>,
/// levés sur le fil du jeu seulement après un succès.
/// </summary>
public sealed class ChatCommandHandler
{
    private readonly IStartSceneUseCase _startScene;
    private readonly IPauseSceneUseCase _pauseScene;
    private readonly IResumeSceneUseCase _resumeScene;
    private readonly IStopSceneUseCase _stopScene;
    private readonly IUiOperations _uiOperations;
    private readonly IGameContext _gameContext;
    private readonly IWindowNavigator _navigator;
    private readonly SceneSettings _settings;

    /// <summary>Initialise le handler de commandes.</summary>
    public ChatCommandHandler(
        IStartSceneUseCase startScene,
        IPauseSceneUseCase pauseScene,
        IResumeSceneUseCase resumeScene,
        IStopSceneUseCase stopScene,
        IUiOperations uiOperations,
        IGameContext gameContext,
        IWindowNavigator navigator,
        SceneSettings settings)
    {
        _startScene = startScene;
        _pauseScene = pauseScene;
        _resumeScene = resumeScene;
        _stopScene = stopScene;
        _uiOperations = uiOperations;
        _gameContext = gameContext;
        _navigator = navigator;
        _settings = settings;
    }

    /// <summary>Levée après un démarrage réussi (commande) : recharge la bibliothèque, rappel de première scène.</summary>
    public event Action? SceneStarted;

    /// <summary>Levée après un arrêt réussi (commande) : recharge la bibliothèque.</summary>
    public event Action? SceneStopped;

    /// <summary>Point d'entrée de la commande, appelé par le gestionnaire Dalamud.</summary>
    public void HandleCommand(string command, string args)
    {
        var trimmed = args.Trim();
        var spaceIndex = trimmed.IndexOf(' ');
        var verb = (spaceIndex < 0 ? trimmed : trimmed[..spaceIndex]).ToLowerInvariant();
        var rest = spaceIndex < 0 ? string.Empty : trimmed[(spaceIndex + 1)..].Trim();

        switch (verb)
        {
            case "start":
                // La commande reste en « Tout le monde » : le mode Selected se règle
                // dans la fenêtre, avant de cliquer sur Démarrer.
                _uiOperations.Run(
                    () => _startScene.ExecuteAsync(rest, _gameContext.GetCurrentPlace(),
                        includeRecentBuffer: false, _settings.Cleaning,
                        ParticipantMode.Everyone, [], _gameContext.CachedPlace),
                    () => SceneStarted?.Invoke());
                break;
            case "pause":
                _uiOperations.Run(() => _pauseScene.ExecuteAsync());
                break;
            case "resume":
                _uiOperations.Run(() => _resumeScene.ExecuteAsync());
                break;
            case "stop":
                _uiOperations.Run(() => _stopScene.ExecuteAsync(), () => SceneStopped?.Invoke());
                break;
            case "config":
                _navigator.OpenSettings();
                break;
            default:
                _navigator.ToggleMainWindow();
                break;
        }
    }
}
