using SceneLog.Domain.Capture;

namespace SceneLog.Domain.UseCases;

/// <summary>Applique la durée du tampon de messages récents.</summary>
public interface ISetBufferMinutesUseCase
{
    /// <summary>
    /// Applique la durée et purge immédiatement les entrées expirées.
    /// </summary>
    /// <param name="minutes">Durée en minutes, de 0 à 60.</param>
    /// <exception cref="ArgumentOutOfRangeException">Si la durée est hors bornes.</exception>
    void Execute(int minutes);
}

/// <inheritdoc/>
public sealed class SetBufferMinutesUseCase : ISetBufferMinutesUseCase
{
    private readonly SceneRecorder _recorder;

    /// <summary>Initialise le use case avec l'enregistreur à modifier.</summary>
    public SetBufferMinutesUseCase(SceneRecorder recorder) => _recorder = recorder;

    /// <inheritdoc/>
    public void Execute(int minutes) => _recorder.SetBufferMinutes(minutes);
}
