using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.Services;
using System.Globalization;

namespace SceneLog.Domain.UseCases;

/// <summary>Démarre une nouvelle scène.</summary>
public interface IStartSceneUseCase
{
    /// <summary>
    /// Démarre la scène de façon synchrone avant tout await, puis met les métadonnées
    /// en file et lance le flush. Remplace un titre vide par « Scène du dd/MM/yyyy HH:mm »
    /// en heure locale et copie les options de nettoyage par défaut.
    /// </summary>
    /// <param name="title">Titre de la scène (vide = titre généré).</param>
    /// <param name="place">Lieu de la scène.</param>
    /// <param name="includeRecentBuffer">Inclure les dernières minutes du tampon.</param>
    /// <param name="defaultCleaning">Options de nettoyage par défaut, copiées dans la scène.</param>
    /// <param name="participantMode">Mode de choix des participants (Everyone par défaut).</param>
    /// <param name="selectedParticipants">Participants choisis en mode Selected, copiés dans la scène.</param>
    /// <param name="gamePlace">Lieu du jeu au démarrage, null si inconnu.</param>
    Task ExecuteAsync(
        string title,
        string place,
        bool includeRecentBuffer,
        CleaningOptions defaultCleaning,
        ParticipantMode participantMode = ParticipantMode.Everyone,
        IReadOnlyList<Speaker>? selectedParticipants = null,
        string? gamePlace = null);
}

/// <inheritdoc/>
public sealed class StartSceneUseCase : IStartSceneUseCase
{
    private readonly SceneRecorder _recorder;
    private readonly ISceneWriteQueue _writeQueue;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;

    public StartSceneUseCase(SceneRecorder recorder, ISceneWriteQueue writeQueue, TimeProvider timeProvider, TimeZoneInfo timeZone)
    {
        _recorder = recorder;
        _writeQueue = writeQueue;
        _timeProvider = timeProvider;
        _timeZone = timeZone;
    }

    /// <inheritdoc/>
    public Task ExecuteAsync(
        string title,
        string place,
        bool includeRecentBuffer,
        CleaningOptions defaultCleaning,
        ParticipantMode participantMode = ParticipantMode.Everyone,
        IReadOnlyList<Speaker>? selectedParticipants = null,
        string? gamePlace = null)
    {
        // Synchrone : l'état change avant tout await. Exception directe si la transition est invalide.
        _recorder.Start(ResolveTitle(title), place, includeRecentBuffer, participantMode, selectedParticipants, gamePlace);

        // Copie des options par défaut : modifier la configuration ensuite ne change pas la scène.
        _recorder.UpdateCurrentScene(s => s.Cleaning = defaultCleaning.Copy());

        _writeQueue.EnqueueScene(_recorder.CurrentScene!);
        return _writeQueue.FlushAsync();
    }

    private string ResolveTitle(string title)
    {
        if (!string.IsNullOrWhiteSpace(title))
            return title;

        var localNow = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        // Séparateurs échappés + culture invariante : le format ne dépend pas de la culture du poste.
        var stamp = localNow.ToString("dd\\/MM\\/yyyy HH\\:mm", CultureInfo.InvariantCulture);
        return $"Scène du {stamp}";
    }
}
