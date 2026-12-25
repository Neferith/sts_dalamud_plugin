using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests de LibraryStore : chargement, versions périmées et erreurs.</summary>
public sealed class LibraryStoreTests
{
    private readonly FakeListScenesUseCase _listScenes = new();
    private readonly FakeListInterruptedScenesUseCase _listInterrupted = new();
    private readonly FakeMainThread _mainThread = new();

    private LibraryStore CreateStore()
        => new(_listScenes, _listInterrupted, _mainThread);

    private static Scene Scene(string title) => new()
    {
        Id = Guid.NewGuid(),
        Title = title,
        Status = SceneStatus.Finished,
    };

    private static SceneLibrary Library(string title)
        => new([Scene(title)], [new UnreadableScene(Guid.NewGuid(), "illisible")]);

    [Fact]
    public async Task Reload_ChargeScenesUnreadableEtInterrupted()
    {
        var store = CreateStore();
        var library = Library("Scène");
        IReadOnlyList<Scene> interrupted = [Scene("Interrompue")];

        store.Reload();
        store.IsLoading.Should().BeTrue();
        await _listScenes.WaitForCallsAsync(1);
        _listScenes.Complete(0, library);

        await _listInterrupted.WaitForCallsAsync(1);
        _listInterrupted.Complete(0, interrupted);
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        store.Scenes.Should().BeSameAs(library.Scenes);
        store.Unreadable.Should().BeSameAs(library.Unreadable);
        store.Interrupted.Should().BeSameAs(interrupted);
        store.IsLoading.Should().BeFalse();
        store.Error.Should().BeNull();
    }

    [Fact]
    public async Task DeuxReloadsRapproches_SeulLeDernierCompte()
    {
        var store = CreateStore();
        var first = Library("Ancienne");
        var second = Library("Récente");
        IReadOnlyList<Scene> firstInterrupted = [Scene("Ancienne interrompue")];
        IReadOnlyList<Scene> secondInterrupted = [Scene("Récente interrompue")];

        store.Reload();
        await _listScenes.WaitForCallsAsync(1);
        store.Reload();
        await _listScenes.WaitForCallsAsync(2);

        // Le second rechargement termine d'abord.
        _listScenes.Complete(1, second);
        await _listInterrupted.WaitForCallsAsync(1);
        _listInterrupted.Complete(0, secondInterrupted);

        // Le premier termine ensuite : son résultat et ses interrompus sont périmés.
        _listScenes.Complete(0, first);
        await _listInterrupted.WaitForCallsAsync(2);
        _listInterrupted.Complete(1, firstInterrupted);

        await _mainThread.WaitForPostsAsync(2);
        _mainThread.Pump();

        store.Scenes.Should().BeSameAs(second.Scenes);
        store.Unreadable.Should().BeSameAs(second.Unreadable);
        store.Interrupted.Should().BeSameAs(secondInterrupted);
        store.IsLoading.Should().BeFalse();
    }

    [Fact]
    public async Task ErreurPuisSucces_LErreurEstEffacee()
    {
        var store = CreateStore();

        store.Reload();
        await _listScenes.WaitForCallsAsync(1);
        _listScenes.Fail(0, new IOException("lecture impossible"));
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        store.Error.Should().Be("lecture impossible");
        store.IsLoading.Should().BeFalse();

        var library = Library("Reconstruite");
        store.Reload();
        await _listScenes.WaitForCallsAsync(2);
        _listScenes.Complete(1, library);
        await _listInterrupted.WaitForCallsAsync(1);
        _listInterrupted.Complete(0, []);
        await _mainThread.WaitForPostsAsync(1);
        _mainThread.Pump();

        store.Error.Should().BeNull();
        store.Scenes.Should().BeSameAs(library.Scenes);
        store.IsLoading.Should().BeFalse();
    }
}
