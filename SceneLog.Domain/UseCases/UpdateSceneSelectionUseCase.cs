using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Modifie le choix des participants de la scène en cours.</summary>
public interface IUpdateSceneSelectionUseCase
{
    /// <summary>
    /// Applique le mode et les participants à la scène active, puis met ses métadonnées
    /// en file pour préserver le choix lors d'un crash. Le changement agit sur les nouvelles
    /// captures sans réécrire le passé ; le passage de Everyone à Selected avec une liste vide
    /// préremplit les personnes ayant parlé, hors joueur local, sous le même verrou.
    /// </summary>
    /// <param name="mode">Nouveau mode de choix des participants.</param>
    /// <param name="participants">Nouvelle liste de participants, copiée dans la scène.</param>
    /// <param name="localPlayer">Joueur local, pour l'exclure du préremplissage (null = inconnu).</param>
    Task ExecuteAsync(ParticipantMode mode, IReadOnlyList<Speaker> participants, Speaker? localPlayer = null);
}

/// <inheritdoc/>
public sealed class UpdateSceneSelectionUseCase : IUpdateSceneSelectionUseCase
{
    private readonly SceneRecorder _recorder;
    private readonly ISceneWriteQueue _writeQueue;

    public UpdateSceneSelectionUseCase(SceneRecorder recorder, ISceneWriteQueue writeQueue)
    {
        _recorder = recorder;
        _writeQueue = writeQueue;
    }

    /// <inheritdoc/>
    public Task ExecuteAsync(ParticipantMode mode, IReadOnlyList<Speaker> participants, Speaker? localPlayer = null)
    {
        // Seule une scène active peut être modifiée, sans écraser le disque après un arrêt.
        if (_recorder.ActiveSceneId is null)
            throw new InvalidOperationException("Aucune scène en cours : démarre une scène avant de modifier les participants.");

        // Préremplissage et changement de mode sous le même verrou, sans fenêtre
        // où un message pourrait être perdu.
        _recorder.UpdateCurrentScene(s =>
        {
            var list = participants.ToList();
            if (mode == ParticipantMode.Selected
                && list.Count == 0
                && s.ParticipantMode == ParticipantMode.Everyone)
            {
                list = s.Speakers
                    .Where(sp => localPlayer is null || !sp.Matches(localPlayer))
                    .ToList();
            }

            s.ParticipantMode = mode;
            s.SelectedParticipants = list;
        });

        _writeQueue.EnqueueScene(_recorder.CurrentScene!);
        return Task.CompletedTask;
    }
}
