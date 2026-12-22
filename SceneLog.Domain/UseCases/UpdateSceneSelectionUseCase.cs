using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Modifie le choix des participants de la scène en cours.</summary>
public interface IUpdateSceneSelectionUseCase
{
    /// <summary>
    /// Applique le mode et la liste de participants à la scène active, puis met ses
    /// métadonnées en file (<see cref="ISceneWriteQueue.EnqueueScene"/>) pour que le
    /// choix survive à un crash dès le cycle d'écriture du writer. Effet immédiat sur
    /// la capture : ajouter quelqu'un ne récupère pas le passé, retirer quelqu'un
    /// garde ses lignes déjà écrites. Refus si aucune scène n'est active.
    /// Passage de Everyone à Selected avec une liste vide : préremplie avec les
    /// personnes ayant déjà parlé (Scene.Speakers, sans le joueur local), dans la
    /// même opération sous le verrou — aucun de leurs messages n'est perdu.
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
        // Scène ACTIVE exigée : après un arrêt, la scène en mémoire est terminée et
        // ne doit pas être modifiée (sa copie écraserait les métadonnées disque).
        if (_recorder.ActiveSceneId is null)
            throw new InvalidOperationException("Aucune scène en cours : démarre une scène avant de modifier les participants.");

        // Tout se fait dans UNE opération sous le verrou de l'enregistreur :
        // le préremplissage lit Scene.Speakers au même instant que le changement
        // de mode, sans fenêtre où un message pourrait être perdu.
        _recorder.UpdateCurrentScene(s =>
        {
            var list = participants.ToList();
            if (mode == ParticipantMode.Selected
                && list.Count == 0
                && s.ParticipantMode == ParticipantMode.Everyone)
            {
                // Passage Everyone → Selected avec liste vide : préremplir avec les
                // personnes ayant déjà parlé, sans le joueur local.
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
