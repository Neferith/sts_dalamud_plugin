using SceneLog.Domain.Models;
using SceneLog.Platform;
using System;
using System.Threading.Tasks;

namespace SceneLog.Services;

/// <summary>
/// Exécution des actions déclenchées par l'interface ou les commandes, avec une
/// gestion d'erreur unique : l'action démarre de façon SYNCHRONE sur le fil du
/// jeu (le changement d'état de l'enregistreur est immédiat), le travail disque
/// continue en arrière-plan, et toute erreur est affichée dans la fenêtre —
/// jamais dans le chat. Sans type Dalamud : testable avec un faux IMainThread.
/// </summary>
public interface IUiOperations
{
    /// <summary>
    /// Exécute une action. L'erreur précédente est effacée AU DÉPART ; une
    /// exception synchrone ou asynchrone est mémorisée dans <see cref="LastError"/>
    /// et signalée par <see cref="Failed"/> ; <paramref name="onSuccess"/> est
    /// appelé sur le fil du jeu, seulement après un succès.
    /// </summary>
    void Run(Func<Task> action, Action? onSuccess = null);

    /// <summary>Une opération est en cours : les boutons sont désactivés.</summary>
    bool InProgress { get; }

    /// <summary>Dernière erreur, affichée dans la fenêtre (sans identifiant de scène).</summary>
    string? LastError { get; }

    /// <summary>Levée quand une opération échoue : le plugin ouvre la fenêtre principale.</summary>
    event Action? Failed;
}

/// <inheritdoc/>
public sealed class UiOperations : IUiOperations
{
    private readonly IMainThread _mainThread;
    private readonly ISceneLogLogger _logger;
    private int _pendingOperations;

    /// <summary>Initialise les opérations UI.</summary>
    public UiOperations(IMainThread mainThread, ISceneLogLogger logger)
    {
        _mainThread = mainThread;
        _logger = logger;
    }

    /// <inheritdoc/>
    public event Action? Failed;

    /// <inheritdoc/>
    public bool InProgress => _pendingOperations > 0;

    /// <inheritdoc/>
    public string? LastError { get; private set; }

    /// <inheritdoc/>
    public void Run(Func<Task> action, Action? onSuccess = null)
    {
        LastError = null;
        try
        {
            // Démarrage synchrone : l'état change AVANT tout await.
            var task = action();
            _pendingOperations++;
            _ = task.ContinueWith(t => _mainThread.Post(() =>
            {
                _pendingOperations--;
                if (t.IsFaulted)
                    ShowError(t.Exception!.GetBaseException());
                else if (!t.IsCanceled)
                    onSuccess?.Invoke();
            }));
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ShowError(Exception ex)
    {
        LastError = ex.Message;
        // L'identifiant de la scène reste dans le log, jamais affiché au joueur.
        var logMessage = SceneException.GetSceneId(ex) is { } sceneId
            ? $"[SceneLog] {ex.Message} (scène {sceneId})"
            : $"[SceneLog] {ex.Message}";
        if (ex is InvalidOperationException)
            _logger.Warning(logMessage);
        else
            _logger.Error(ex, logMessage);
        Failed?.Invoke();
    }
}
