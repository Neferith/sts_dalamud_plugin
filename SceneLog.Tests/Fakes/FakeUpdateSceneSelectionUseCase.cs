using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>Sélection capturée lors d'un appel au use case.</summary>
public sealed record SceneSelectionRequest(
    ParticipantMode Mode,
    IReadOnlyList<Speaker> Participants,
    Speaker? LocalPlayer);

/// <summary>Modification de sélection factice, avec échec configurable.</summary>
public sealed class FakeUpdateSceneSelectionUseCase : IUpdateSceneSelectionUseCase
{
    /// <summary>Appels capturés.</summary>
    public List<SceneSelectionRequest> Requests { get; } = [];

    /// <summary>Échec facultatif retourné par le use case.</summary>
    public Exception? Failure { get; set; }

    /// <inheritdoc/>
    public Task ExecuteAsync(
        ParticipantMode mode,
        IReadOnlyList<Speaker> participants,
        Speaker? localPlayer = null)
    {
        Requests.Add(new SceneSelectionRequest(mode, participants.ToList(), localPlayer));
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}
