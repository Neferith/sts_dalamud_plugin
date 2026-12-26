namespace SceneLog.Tests.Fakes;

/// <summary>Horloge factice pour les tests : l'heure ne bouge que via <see cref="Advance"/>.</summary>
public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public FakeTimeProvider(DateTimeOffset start)
    {
        _now = start;
    }

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now = _now.Add(by);
}
