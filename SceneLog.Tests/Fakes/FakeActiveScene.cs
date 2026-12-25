namespace SceneLog.Tests.Fakes;

/// <summary>Scène active factice : seul l'identifiant actif est exposé au view model.</summary>
public sealed class FakeActiveScene : SceneLog.Domain.Capture.IActiveScene
{
    /// <inheritdoc/>
    public Guid? ActiveSceneId { get; set; }
}
