using SceneLog.Domain.Capture;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Arrête la scène en cours.</summary>
public interface IStopSceneUseCase
{
    /// <summary>Arrêt synchrone (Finished + EndedAt), puis métadonnées mises en file et flush.</summary>
    Task ExecuteAsync();
}

/// <inheritdoc/>
public sealed class StopSceneUseCase : IStopSceneUseCase
{
    private readonly SceneRecorder _recorder;
    private readonly ISceneWriteQueue _writeQueue;

    public StopSceneUseCase(SceneRecorder recorder, ISceneWriteQueue writeQueue)
    {
        _recorder = recorder;
        _writeQueue = writeQueue;
    }

    /// <inheritdoc/>
    public Task ExecuteAsync()
    {
        _recorder.Stop();
        _writeQueue.EnqueueScene(_recorder.CurrentScene!);
        return _writeQueue.FlushAsync();
    }
}
