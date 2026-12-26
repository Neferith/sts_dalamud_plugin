using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>Modification de la durée du tampon factice, avec échec configurable.</summary>
public sealed class FakeSetBufferMinutesUseCase : ISetBufferMinutesUseCase
{
    /// <summary>Durées reçues, dans l'ordre des appels.</summary>
    public List<int> Requests { get; } = [];

    /// <summary>Échec facultatif levé par l'application.</summary>
    public Exception? Failure { get; set; }

    /// <inheritdoc/>
    public void Execute(int minutes)
    {
        Requests.Add(minutes);
        if (Failure is not null)
            throw Failure;
    }
}
