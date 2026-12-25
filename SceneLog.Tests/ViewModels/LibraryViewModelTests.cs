using FluentAssertions;
using SceneLog.Domain.Library;
using SceneLog.Domain.Models;
using SceneLog.Domain.Repositories;
using SceneLog.Resources;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests de LibraryViewModel : filtre, cache, blocages et actions.</summary>
public sealed class LibraryViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);

    private sealed class Fixture
    {
        public FakeListScenesUseCase ListScenes { get; } = new();
        public FakeListInterruptedScenesUseCase ListInterrupted { get; } = new();
        public FakeMainThread MainThread { get; } = new();
        public FakeSceneLogLogger Logger { get; } = new();
        public FakeLibraryActionUseCases Actions { get; } = new();
        public FakeRecordingStatus Status { get; } = new();
        public FakeWindowNavigator Navigator { get; } = new();
        public FakeTimeProvider Clock { get; } = new(T0);
        public UiOperations Ui { get; }
        public LibraryStore Store { get; }
        public LibraryViewModel Vm { get; }

        public Fixture()
        {
            Ui = new UiOperations(MainThread, Logger);
            Store = new LibraryStore(ListScenes, ListInterrupted, MainThread);
            Vm = new LibraryViewModel(
                Store,
                Actions,
                Actions,
                Status,
                Ui,
                Navigator,
                Clock);
        }

        public async Task<SceneLibrary> LoadAsync(
            IReadOnlyList<Scene> scenes,
            IReadOnlyList<UnreadableScene>? unreadable = null)
        {
            var call = ListScenes.Calls;
            var library = new SceneLibrary(scenes, unreadable ?? []);

            Vm.Reload();
            Vm.IsLoading.Should().BeTrue();
            await ListScenes.WaitForCallsAsync(call + 1);
            ListScenes.Complete(call, library);
            await ListInterrupted.WaitForCallsAsync(call + 1);
            ListInterrupted.Complete(call, []);
            await MainThread.WaitForPostsAsync(1);
            MainThread.Pump();

            Vm.IsLoading.Should().BeFalse();
            return library;
        }
    }

    private readonly Fixture _f = new();

    private static Scene MakeScene(string title, DateTimeOffset at, string place = "")
        => new()
        {
            Id = Guid.NewGuid(),
            Title = title,
            Place = place,
            StartedAt = at,
            Status = SceneStatus.Finished,
        };

    [Fact]
    public async Task Filtre_EtCache_RecalculentSeulementSiUneEntreeChange()
    {
        var alpha = MakeScene("Alpha", T0, "Taverne");
        var beta = MakeScene("Beta", T0.AddMinutes(1), "Auberge");
        var unreadable = new UnreadableScene(Guid.NewGuid(), "illisible");
        var library = await _f.LoadAsync([alpha, beta], [unreadable]);
        _f.Vm.Unreadable.Should().BeSameAs(library.Unreadable);

        _f.Vm.SearchQuery = "alpha";
        var first = _f.Vm.VisibleScenes;
        first.Should().ContainSingle().Which.Should().Be(alpha);
        _f.Vm.VisibleScenes.Should().BeSameAs(first);

        _f.Vm.SearchQuery = "auberge";
        var second = _f.Vm.VisibleScenes;
        second.Should().NotBeSameAs(first);
        second.Should().ContainSingle().Which.Should().Be(beta);

        _f.Vm.SearchQuery = string.Empty;
        var all = _f.Vm.VisibleScenes;
        all.Should().Equal(beta, alpha);

        await _f.LoadAsync([alpha]);
        _f.Vm.VisibleScenes.Should().NotBeSameAs(all);
        _f.Vm.VisibleScenes.Should().ContainSingle().Which.Should().Be(alpha);
    }

    [Fact]
    public async Task VisibleScenes_ChangementDeJour_InvalideLeCache()
    {
        var old = MakeScene("Ancienne", T0.AddDays(-6));
        var recent = MakeScene("Récente", T0);
        await _f.LoadAsync([old, recent]);
        _f.Vm.DatePreset = LibraryDatePreset.Last7Days;

        var first = _f.Vm.VisibleScenes;
        first.Should().Contain(old);

        _f.Clock.Advance(TimeSpan.FromDays(2));
        var second = _f.Vm.VisibleScenes;

        second.Should().NotBeSameAs(first);
        second.Should().Contain(recent);
        second.Should().NotContain(old);
    }

    [Fact]
    public async Task BlockedReason_RespecteOrdreOccupePuisActivePuisPending()
    {
        var sceneId = Guid.NewGuid();
        _f.Status.ActiveSceneId = sceneId;
        _f.Status.PendingSceneIds = new HashSet<Guid> { sceneId };
        _f.Vm.Update();
        _f.Actions.PendingRename = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        _f.Vm.Rename(sceneId, "Titre", "Lieu");
        _f.Vm.IsBusy.Should().BeTrue();
        _f.Vm.BlockedReason(sceneId).Should().Be(Strings.BlockedBusy);

        _f.Actions.PendingRename.SetResult(true);
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.Pump();
        _f.Vm.IsBusy.Should().BeFalse();
        _f.Vm.IsActive(sceneId).Should().BeTrue();
        _f.Vm.BlockedReason(sceneId).Should().Be(Strings.BlockedActiveScene);

        _f.Status.ActiveSceneId = null;
        _f.Vm.Update();
        _f.Vm.IsActive(sceneId).Should().BeFalse();
        _f.Vm.BlockedReason(sceneId).Should().Be(Strings.BlockedPendingEntries);

        _f.Status.PendingSceneIds = new HashSet<Guid>();
        _f.Vm.Update();
        _f.Vm.BlockedReason(sceneId).Should().BeNull();
    }

    [Fact]
    public void Update_LitActiveSceneIdEtPendingSceneIdsUneSeuleFois()
    {
        var sceneId = Guid.NewGuid();
        _f.Status.ActiveSceneId = sceneId;
        _f.Status.PendingSceneIds = new HashSet<Guid> { sceneId };

        _f.Vm.Update();
        _ = _f.Vm.IsActive(sceneId);
        _ = _f.Vm.BlockedReason(sceneId);

        _f.Status.ActiveSceneIdReadCount.Should().Be(1);
        _f.Status.PendingSceneIdsReadCount.Should().Be(1);
    }

    [Fact]
    public async Task Rename_Succes_TransmetLesValeursPuisRecharge()
    {
        var sceneId = Guid.NewGuid();

        _f.Vm.Rename(sceneId, "Nouveau titre", "Nouveau lieu");
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.Pump();

        _f.Actions.RenameRequests.Should().ContainSingle()
            .Which.Should().Be(new RenameSceneRequest(sceneId, "Nouveau titre", "Nouveau lieu"));
        await _f.ListScenes.WaitForCallsAsync(1);
        _f.Ui.LastError.Should().BeNull();
    }

    [Fact]
    public async Task Rename_Echec_NeRechargePas()
    {
        _f.Actions.RenameFailure = new IOException("échec renommage");

        _f.Vm.Rename(Guid.NewGuid(), "Titre", "Lieu");
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.Pump();

        _f.ListScenes.Calls.Should().Be(0);
        _f.Ui.LastError.Should().Be("échec renommage");
    }

    [Fact]
    public async Task Delete_Succes_TransmetIdPuisRecharge()
    {
        var sceneId = Guid.NewGuid();

        _f.Vm.Delete(sceneId);
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.Pump();

        _f.Actions.DeleteRequests.Should().ContainSingle().Which.Should().Be(sceneId);
        await _f.ListScenes.WaitForCallsAsync(1);
        _f.Ui.LastError.Should().BeNull();
    }

    [Fact]
    public async Task Delete_Echec_NeRechargePas()
    {
        _f.Actions.DeleteFailure = new IOException("échec suppression");

        _f.Vm.Delete(Guid.NewGuid());
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.Pump();

        _f.ListScenes.Calls.Should().Be(0);
        _f.Ui.LastError.Should().Be("échec suppression");
    }

    [Fact]
    public void OpenReaderEtOpenExport_TransmettentLaSceneEtLeTitre()
    {
        var sceneId = Guid.NewGuid();

        _f.Vm.OpenReader(sceneId, "Titre");
        _f.Vm.OpenExport(sceneId, "Titre");

        _f.Navigator.OpenedReaders.Should().ContainSingle()
            .Which.Should().Be((sceneId, "Titre"));
        _f.Navigator.OpenedExports.Should().ContainSingle()
            .Which.Should().Be((sceneId, "Titre"));
    }
}
