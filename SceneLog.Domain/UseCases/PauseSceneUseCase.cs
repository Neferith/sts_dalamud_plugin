using SceneLog.Domain.Capture;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Met la scène en cours en pause.</summary>
public interface IPauseSceneUseCase
{
    /// <summary>Pause synchrone, puis métadonnées mises en file et flush.</summary>
    Task ExecuteAsync();
}

/// <inheritdoc/>
public sealed class PauseSceneUseCase : IPauseSceneUseCase
{
    private readonly SceneRecorder _recorder;
    private readonly ISceneWriteQueue _writeQueue;

    public PauseSceneUseCase(SceneRecorder recorder, ISceneWriteQueue writeQueue)
    {
        _recorder = recorder;
        _writeQueue = writeQueue;
    }

    /// <inheritdoc/>
    public Task ExecuteAsync()
    {
        _recorder.Pause();
        _writeQueue.EnqueueScene(_recorder.CurrentScene!);
        return _writeQueue.FlushAsync();
    }
}
