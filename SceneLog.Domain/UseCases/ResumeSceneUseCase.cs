using SceneLog.Domain.Capture;
using SceneLog.Domain.Services;

namespace SceneLog.Domain.UseCases;

/// <summary>Reprend une scène en pause.</summary>
public interface IResumeSceneUseCase
{
    /// <summary>Reprise synchrone, puis métadonnées mises en file et flush.</summary>
    Task ExecuteAsync();
}

/// <inheritdoc/>
public sealed class ResumeSceneUseCase : IResumeSceneUseCase
{
    private readonly SceneRecorder _recorder;
    private readonly ISceneWriteQueue _writeQueue;

    public ResumeSceneUseCase(SceneRecorder recorder, ISceneWriteQueue writeQueue)
    {
        _recorder = recorder;
        _writeQueue = writeQueue;
    }

    /// <inheritdoc/>
    public Task ExecuteAsync()
    {
        _recorder.Resume();
        _writeQueue.EnqueueScene(_recorder.CurrentScene!);
        return _writeQueue.FlushAsync();
    }
}
