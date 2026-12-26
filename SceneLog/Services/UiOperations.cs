using SceneLog.Domain.Models;
using SceneLog.Platform;
using System;
using System.Threading.Tasks;

namespace SceneLog.Services;

/// <summary>Exécute les actions UI sur le fil du jeu, avec le travail disque en arrière-plan et les erreurs affichées dans la fenêtre, jamais dans le chat.</summary>
public interface IUiOperations
{
    /// <summary>Efface l'erreur précédente, mémorise tout échec dans LastError et appelle onSuccess sur le fil du jeu après un succès.</summary>
    void Run(Func<Task> action, Action? onSuccess = null);

    /// <summary>Une opération est en cours : les boutons sont désactivés.</summary>
    bool InProgress { get; }

    /// <summary>Dernière erreur, affichée dans la fenêtre (sans identifiant de scène).</summary>
    string? LastError { get; }

    /// <summary>Levée quand une opération échoue : le plugin ouvre la fenêtre principale.</summary>
    event Action? Failed;
}

/// <inheritdoc/>
/// <summary>Implémente la gestion centralisée des actions et erreurs UI.</summary>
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
            // Démarrage synchrone pour que l'état change avant tout await.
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
