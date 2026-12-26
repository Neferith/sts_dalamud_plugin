using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SceneLog.ViewModels;

/// <summary>Bibliothèque partagée dont seul le dernier rechargement est appliqué sur le fil du jeu.</summary>
/// <remarks>Les erreurs sont mémorisées sans nouvel essai automatique ; le service n'est pas IDisposable.</remarks>
public sealed class LibraryStore
{
    private readonly IListScenesUseCase _listScenes;
    private readonly IListInterruptedScenesUseCase _listInterrupted;
    private readonly IMainThread _mainThread;
    private int _version;

    /// <summary>Initialise le store avec ses deux lectures et le fil du jeu.</summary>
    public LibraryStore(
        IListScenesUseCase listScenes,
        IListInterruptedScenesUseCase listInterrupted,
        IMainThread mainThread)
    {
        _listScenes = listScenes;
        _listInterrupted = listInterrupted;
        _mainThread = mainThread;
    }

    /// <summary>Scènes lisibles, de la plus récente à la plus ancienne.</summary>
    public IReadOnlyList<Scene> Scenes { get; private set; } = [];

    /// <summary>Dossiers dont le scene.json est illisible.</summary>
    public IReadOnlyList<UnreadableScene> Unreadable { get; private set; } = [];

    /// <summary>Scènes interrompues, hors scène active.</summary>
    public IReadOnlyList<Scene> Interrupted { get; private set; } = [];

    /// <summary>Un rechargement est en cours.</summary>
    public bool IsLoading { get; private set; }

    /// <summary>Dernière erreur de chargement, null après un lancement ou un succès.</summary>
    public string? Error { get; private set; }

    /// <summary>Recharge en conservant les listes actuelles ; un résultat périmé est ignoré sur le fil du jeu.</summary>
    public void Reload()
    {
        var version = ++_version;
        IsLoading = true;
        Error = null;

        _ = Task.Run(async () =>
        {
            try
            {
                var library = await _listScenes.ExecuteAsync();
                var interrupted = await _listInterrupted.ExecuteAsync();
                _mainThread.Post(() =>
                {
                    if (version != _version)
                        return;

                    Scenes = library.Scenes;
                    Unreadable = library.Unreadable;
                    Interrupted = interrupted;
                    IsLoading = false;
                });
            }
            catch (Exception ex)
            {
                _mainThread.Post(() =>
                {
                    if (version != _version)
                        return;

                    Error = ex.Message;
                    IsLoading = false;
                });
            }
        });
    }
}
