using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;

namespace SceneLog.Tests.Fakes;

/// <summary>Valeurs capturées au clic sur Démarrer.</summary>
public sealed record StartSceneRequest(
    string Title,
    string Place,
    bool IncludeRecent,
    CleaningOptions Cleaning,
    ParticipantMode Mode,
    IReadOnlyList<Speaker> Participants,
    string? GamePlace);

/// <summary>Démarrage de scène factice, capturé puis complété par le test.</summary>
public sealed class FakeStartSceneUseCase : IStartSceneUseCase
{
    private readonly List<TaskCompletionSource<bool>> _tasks = new();
    private readonly List<StartSceneRequest> _requests = new();

    /// <summary>Nombre d'appels reçus.</summary>
    public int Calls
    {
        get { lock (_tasks) return _tasks.Count; }
    }

    /// <summary>Valeurs capturées à chaque appel.</summary>
    public IReadOnlyList<StartSceneRequest> Requests
    {
        get { lock (_tasks) return _requests.ToArray(); }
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
        lock (_tasks)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _tasks.Add(tcs);
            _requests.Add(new StartSceneRequest(
                title,
                place,
                includeRecentBuffer,
                defaultCleaning,
                participantMode,
                selectedParticipants?.ToList() ?? [],
                gamePlace));
            return tcs.Task;
        }
    }

    /// <summary>Attend que <paramref name="count"/> appels aient été reçus.</summary>
    public async Task WaitForCallsAsync(int count)
    {
        for (var i = 0; i < 200 && Calls < count; i++)
            await Task.Delay(5);
        Calls.Should().BeGreaterThanOrEqualTo(count);
    }

    /// <summary>Réussit un appel.</summary>
    public void Complete(int callIndex)
    {
        TaskCompletionSource<bool> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetResult(true);
    }

    /// <summary>Fait échouer un appel.</summary>
    public void Fail(int callIndex, Exception exception)
    {
        TaskCompletionSource<bool> tcs;
        lock (_tasks) tcs = _tasks[callIndex];
        tcs.SetException(exception);
    }
}
