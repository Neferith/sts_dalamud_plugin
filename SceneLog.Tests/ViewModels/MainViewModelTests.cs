using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.Services;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests de MainViewModel : erreurs, onglets, bandeau et rappel.</summary>
public sealed class MainViewModelTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);

    private sealed class Fixture : IDisposable
    {
        private MainViewModel? _vm;

        public FakeRecordingStatus Status { get; } = new();
        public FakeStartSceneUseCase StartUseCase { get; } = new();
        public FakeInterruptedSceneUseCases InterruptedUseCases { get; } = new();
        public FakeUpdateSceneSelectionUseCase UpdateSelection { get; } = new();
        public FakeListScenesUseCase ListScenes { get; } = new();
        public FakeListInterruptedScenesUseCase ListInterrupted { get; } = new();
        public FakeMainThread MainThread { get; } = new();
        public FakeSceneLogLogger Logger { get; } = new();
        public FakeGameContext Game { get; } = new();
        public FakeWindowNavigator Navigator { get; } = new();
        public FakeSceneStateUseCases StateUseCases { get; } = new();
        public FakeSceneWriteQueue WriteQueue { get; } = new();
        public FakeTimeProvider Clock { get; } = new(T0);
        public SceneSettings Settings { get; } = new();
        public FakeSettingsStore SettingsStore { get; }
        public UiOperations Ui { get; }
        public LibraryStore Library { get; }
        public ParticipantsViewModel Participants { get; }
        public RecordingViewModel Recording { get; }
        public string? StartupWarning { get; set; }

        public MainViewModel Vm => _vm ??= new MainViewModel(
            StateUseCases,
            StateUseCases,
            StateUseCases,
            Recording,
            Library,
            Ui,
            WriteQueue,
            SettingsStore,
            Navigator,
            Clock,
            StartupWarning);

        public Fixture()
        {
            SettingsStore = new FakeSettingsStore(Settings);
            Ui = new UiOperations(MainThread, Logger);
            Library = new LibraryStore(ListScenes, ListInterrupted, MainThread);
            Participants = new ParticipantsViewModel(Status, UpdateSelection, Ui, Game);
            Recording = new RecordingViewModel(
                StartUseCase,
                InterruptedUseCases,
                InterruptedUseCases,
                Status,
                Library,
                Participants,
                Ui,
                Game,
                SettingsStore,
                Navigator);
        }

        public Scene ActivateScene(RecorderState state = RecorderState.Recording)
        {
            var scene = new Scene
            {
                Id = Guid.NewGuid(),
                Title = "Titre",
                Status = state == RecorderState.Paused ? SceneStatus.Paused : SceneStatus.Recording,
                StartedAt = Clock.GetUtcNow().AddSeconds(-42),
                EntryCount = 128,
            };
            Status.CurrentScene = scene;
            Status.ActiveSceneId = scene.Id;
            Status.State = state;
            Recording.Update();
            return scene;
        }

        public async Task PumpOneAsync()
        {
            await MainThread.WaitForPostsAsync(1);
            MainThread.Pump();
        }

        public async Task FailLibraryLoadAsync()
        {
            var call = ListScenes.Calls;
            Library.Reload();
            await ListScenes.WaitForCallsAsync(call + 1);
            ListScenes.Fail(call, new IOException("bibliothèque"));
            await PumpOneAsync();
        }

        public void Dispose() => Recording.Dispose();
    }

    private readonly Fixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public async Task Errors_RespecteOrdreCommandeEcritureDemarrageBibliotheque()
    {
        _f.StartupWarning = "démarrage";
        var vm = _f.Vm;
        _f.Ui.Run(() => Task.FromException(new IOException("commande")));
        await _f.PumpOneAsync();
        _f.WriteQueue.LastError = "écriture";
        await _f.FailLibraryLoadAsync();

        vm.Errors.Should().Equal("commande", "écriture", "démarrage", "bibliothèque");
    }

    [Fact]
    public async Task SelectTab_BibliothequeRechargeLesAutresOngletsNon()
    {
        var vm = _f.Vm;
        vm.Tab.Should().Be(MainTab.Recording);

        vm.SelectTab(MainTab.Library);
        vm.Tab.Should().Be(MainTab.Library);
        await _f.ListScenes.WaitForCallsAsync(1);

        vm.SelectTab(MainTab.Settings);
        vm.SelectTab(MainTab.Recording);
        _f.ListScenes.Calls.Should().Be(1);
    }

    [Fact]
    public void Bandeau_EnCoursEnPauseEtAbsent_UtiliseLeSnapshotRecording()
    {
        var vm = _f.Vm;
        vm.HasBanner.Should().BeFalse();

        var scene = _f.ActivateScene();
        vm.HasBanner.Should().BeTrue();
        vm.IsPaused.Should().BeFalse();
        vm.BannerText.Should().Be("00:42  Titre, 128 lignes");

        var readCount = _f.Status.CurrentSceneReadCount;
        _ = vm.HasBanner;
        _ = vm.BannerText;
        _f.Status.CurrentSceneReadCount.Should().Be(readCount);

        scene.Status = SceneStatus.Paused;
        _f.Status.State = RecorderState.Paused;
        _f.Status.CurrentScene = scene;
        _f.Recording.Update();
        vm.IsPaused.Should().BeTrue();
        vm.BannerText.Should().Be(Strings.BannerPaused + "  Titre, 128 lignes");

        _f.Status.ActiveSceneId = null;
        _f.Recording.Update();
        vm.HasBanner.Should().BeFalse();
    }

    [Fact]
    public void Bandeau_OuvrirLectureEtExport_UtiliseLaSceneActive()
    {
        var scene = _f.ActivateScene();
        var vm = _f.Vm;

        vm.OpenReader();
        vm.OpenExport();

        _f.Navigator.OpenedReaders.Should().ContainSingle()
            .Which.Should().Be((scene.Id, scene.Title));
        _f.Navigator.OpenedExports.Should().ContainSingle()
            .Which.Should().Be((scene.Id, scene.Title));
    }

    [Fact]
    public async Task PauseEtResume_AppellentLeursUseCases()
    {
        _f.ActivateScene();
        var vm = _f.Vm;

        vm.Pause();
        await _f.PumpOneAsync();
        vm.Resume();
        await _f.PumpOneAsync();

        _f.StateUseCases.PauseCalls.Should().Be(1);
        _f.StateUseCases.ResumeCalls.Should().Be(1);
    }

    [Fact]
    public async Task Stop_Succes_RechargeLaBibliotheque()
    {
        _f.ActivateScene();
        var vm = _f.Vm;

        vm.Stop();
        _f.StateUseCases.StopCalls.Should().Be(1);
        vm.IsBusy.Should().BeTrue();
        await _f.PumpOneAsync();

        vm.IsBusy.Should().BeFalse();
        await _f.ListScenes.WaitForCallsAsync(1);
        _f.Ui.LastError.Should().BeNull();
    }

    [Fact]
    public async Task Stop_Echec_NeRechargePas()
    {
        _f.ActivateScene();
        _f.StateUseCases.StopFailure = new IOException("échec arrêt");
        var vm = _f.Vm;

        vm.Stop();
        await _f.PumpOneAsync();

        _f.ListScenes.Calls.Should().Be(0);
        _f.Ui.LastError.Should().Be("échec arrêt");
    }

    [Fact]
    public void Rappel_AffichePuisNoteCommeVuSeulementALaFermeture()
    {
        var vm = _f.Vm;
        vm.IsReminderVisible.Should().BeFalse();

        vm.ShowReminderIfNeeded().Should().BeTrue();
        vm.IsReminderVisible.Should().BeTrue();
        _f.Settings.ReminderSeen.Should().BeFalse();
        _f.SettingsStore.SaveCount.Should().Be(0);

        vm.DismissReminder();
        vm.IsReminderVisible.Should().BeFalse();
        _f.Settings.ReminderSeen.Should().BeTrue();
        _f.SettingsStore.SaveCount.Should().Be(1);
        vm.ShowReminderIfNeeded().Should().BeFalse();
    }
}
