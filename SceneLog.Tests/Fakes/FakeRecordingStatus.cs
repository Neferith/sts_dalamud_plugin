using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;

namespace SceneLog.Tests.Fakes;

/// <summary>État d'enregistrement factice, avec compteurs de copies pour Update().</summary>
public sealed class FakeRecordingStatus : IRecordingStatus
{
    private Scene? _currentScene;
    private Guid? _activeSceneId;

    /// <summary>Nombre de lectures de CurrentScene.</summary>
    public int CurrentSceneReadCount { get; private set; }

    /// <summary>Nombre de lectures d'ActiveSceneId.</summary>
    public int ActiveSceneIdReadCount { get; private set; }

    /// <inheritdoc/>
    public Scene? CurrentScene
    {
        get
        {
            CurrentSceneReadCount++;
            return _currentScene;
        }
        set => _currentScene = value;
    }

    /// <inheritdoc/>
    public Guid? ActiveSceneId
    {
        get
        {
            ActiveSceneIdReadCount++;
            return _activeSceneId;
        }
        set => _activeSceneId = value;
    }

    /// <inheritdoc/>
    public RecorderState State { get; set; }

    /// <inheritdoc/>
    public int BufferedCount { get; set; }

    /// <inheritdoc/>
    public IReadOnlyList<Speaker> RecentBufferSpeakers { get; set; } = [];

    /// <inheritdoc/>
    public IReadOnlyList<Speaker> OutOfSelectionSpeakers { get; set; } = [];
}
