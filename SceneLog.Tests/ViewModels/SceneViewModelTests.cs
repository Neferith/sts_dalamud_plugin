using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using SceneLog.Resources;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests du chargement, des modifications et du suivi de la vue scène.</summary>
public sealed class SceneViewModelTests
{
    private static readonly Speaker Alice = new("Alice Durand", "Cerberus");
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class Fixture
    {
        public Guid SceneId { get; } = Guid.NewGuid();
        public FakeSceneReader Reader { get; } = new();
        public FakeUpdateSceneReadingUseCase Updates { get; } = new();
        public FakeActiveScene Active { get; } = new();
        public FakeWindowNavigator Navigator { get; } = new();
        public FakeMainThread MainThread { get; } = new();
        public FakeSceneLogLogger Logger { get; } = new();
        public FakeTimeProvider Time { get; } = new(Start);

        public Fixture()
        {
            Active.ActiveSceneId = SceneId;
        }

        public SceneViewModel CreateVm(Guid? sceneId = null, string title = "Titre brut")
            => new(sceneId ?? SceneId, title, Reader, Updates, Active, Navigator, MainThread, Logger, Time);

        public Scene MakeScene(Action<Scene>? configure = null)
        {
            var scene = new Scene
            {
                Id = SceneId,
                Title = "Scène de test",
                Place = "Taverne",
                StartedAt = Start,
                Status = SceneStatus.Finished,
                EntryCount = 1,
                Speakers = [Alice],
            };
            configure?.Invoke(scene);
            return scene;
        }

        public static SceneEntry Entry(int id = 1, string text = "Bonjour")
            => new(id, Start.AddSeconds(id), SceneChannel.Say, null, Alice, text);

        public SceneReadResult ReadResult(Scene? scene, params SceneEntry[] entries)
            => new(scene, new SceneEntriesPage(entries, 0, 100), []);

        public async Task PumpUntilAsync(Func<bool> condition)
        {
            for (var i = 0; i < 200; i++)
            {
                MainThread.Pump();
                if (condition())
                    return;
                await Task.Delay(5);
            }
            MainThread.Pump();
            condition().Should().BeTrue("l'état attendu doit être atteint après le pompage des continuations");
        }

        public async Task LoadInitialAsync(
            SceneViewModel vm,
            Action<Scene>? configure = null,
            SceneEntry? entry = null)
        {
            Reader.Complete(0, ReadResult(MakeScene(configure), entry ?? Entry()));
            await PumpUntilAsync(() => !vm.IsLoading && vm.Scene is not null
                && (vm.VisibleRows.Count > 0 || vm.HiddenCount > 0));
        }

        public async Task CompleteModificationAsync(SceneViewModel vm, int callIndex, Action<Scene>? configure = null)
        {
            Updates.Complete(callIndex, MakeScene(configure));
            await PumpUntilAsync(() => !vm.IsBusy && !vm.IsLoading);
        }
    }

    private readonly Fixture _f = new();

    [Fact]
    public void RienNeDemarreAvantStart()
    {
        var vm = _f.CreateVm();

        vm.IsLoading.Should().BeFalse();
        vm.Scene.Should().BeNull();
        vm.Title.Should().Be("Titre brut");
        _f.Reader.Calls.Should().Be(0);
        _f.Updates.Calls.Should().Be(0);
    }

    [Fact]
    public void UpdateAvantStart_NeLanceAucunChargement()
    {
        var vm = _f.CreateVm();

        _f.Time.Advance(TimeSpan.FromSeconds(2));
        vm.Update();
        _f.Active.ActiveSceneId = null;
        vm.Update();

        _f.Reader.Calls.Should().Be(0, "ni le rafraîchissement périodique ni celui de fin ne partent avant Start");
        vm.IsLoading.Should().BeFalse();
    }

    [Fact]
    public async Task ChargementPuisRecalcul_LignesVisiblesEtIsLoading()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        vm.IsLoading.Should().BeTrue();

        await _f.LoadInitialAsync(vm);

        vm.IsLoading.Should().BeFalse();
        vm.Scene.Should().NotBeNull();
        vm.VisibleRows.Should().ContainSingle();
        vm.VisibleRows[0].Text.Should().Be("Bonjour");
        vm.HiddenCount.Should().Be(0);
        vm.IgnoredLines.Should().Be(0);
        vm.PresentChannels.Should().ContainSingle().Which.Should().Be(SceneChannel.Say);
        vm.FormatRow(vm.VisibleRows[0]).Text.Should().Contain("Alice Durand");
    }

    [Fact]
    public async Task SceneEnCours_PasDeRefreshAvantUneSeconde_UnSeulALaFois()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm);

        _f.Time.Advance(TimeSpan.FromMilliseconds(999));
        vm.Update();
        _f.Reader.Calls.Should().Be(1);

        _f.Time.Advance(TimeSpan.FromMilliseconds(1));
        vm.Update();
        await _f.Reader.WaitForCallsAsync(2);
        _f.Reader.Requests[1].Offset.Should().Be(100);

        _f.Time.Advance(TimeSpan.FromSeconds(2));
        vm.Update();
        _f.Reader.Calls.Should().Be(2, "le rafraîchissement précédent est encore en vol");

        _f.Reader.Complete(1, _f.ReadResult(_f.MakeScene()));
        await _f.PumpUntilAsync(() => !vm.IsLoading);
        _f.Reader.Calls.Should().Be(2);
    }

    [Fact]
    public async Task SceneTerminee_AucunRefreshPeriodique()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm);

        _f.Time.Advance(TimeSpan.FromSeconds(5));
        vm.Update();

        _f.Reader.Calls.Should().Be(1);
        vm.IsCurrentScene.Should().BeFalse();
    }

    [Fact]
    public async Task FinDeScenePendantChargement_RefreshFinalPartApres()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        _f.Active.ActiveSceneId = null;
        vm.Update();
        _f.Reader.Calls.Should().Be(1, "le chargement initial est encore en vol");

        _f.Reader.Complete(0, _f.ReadResult(_f.MakeScene(), Fixture.Entry()));
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.PumpSingle().Should().BeTrue();

        vm.Update();
        await _f.Reader.WaitForCallsAsync(2);
        _f.Reader.Requests[1].Offset.Should().Be(100);

        _f.Reader.Complete(1, _f.ReadResult(_f.MakeScene()));
        await _f.PumpUntilAsync(() => !vm.IsLoading && vm.VisibleRows.Count == 1);
        vm.IsCurrentScene.Should().BeFalse();
    }

    [Fact]
    public async Task ScrollToBottom_LeveParLeRecalcPuisAcquitte()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        _f.Reader.Complete(0, _f.ReadResult(_f.MakeScene(), Fixture.Entry()));
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.PumpSingle().Should().BeTrue();

        vm.ScrollToBottomRequested.Should().BeFalse("le chargement mémorise seulement la demande");
        vm.IsLoading.Should().BeTrue("le recalcul est maintenant en cours");

        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.PumpSingle().Should().BeTrue();
        vm.ScrollToBottomRequested.Should().BeTrue();
        vm.IsLoading.Should().BeFalse();

        vm.Update();
        vm.ScrollToBottomRequested.Should().BeTrue("la demande reste tant que la vue ne l'a pas acquittée");
        vm.AcknowledgeScroll();
        vm.ScrollToBottomRequested.Should().BeFalse();
    }

    [Fact]
    public async Task ModificationSeule_AucunScrollToBottom()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm);

        vm.SetKeepRolls(false);
        await _f.Updates.WaitForCallsAsync(1);
        vm.IsBusy.Should().BeTrue();
        await _f.CompleteModificationAsync(vm, 0);

        vm.ScrollToBottomRequested.Should().BeFalse();
        vm.Scene!.Cleaning.KeepRolls.Should().BeFalse();
        vm.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task ModificationPendantChargement_AucuneDesDeuxPerdue()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        vm.SetKeepRolls(false);
        await _f.Updates.WaitForCallsAsync(1);
        _f.Updates.Complete(0, _f.MakeScene());
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.PumpSingle().Should().BeTrue();

        _f.Reader.Complete(0, _f.ReadResult(_f.MakeScene(), Fixture.Entry()));
        await _f.PumpUntilAsync(() => !vm.IsLoading && !vm.IsBusy
            && vm.VisibleRows.Count == 1 && vm.Scene?.Cleaning.KeepRolls == false);

        vm.VisibleRows.Should().ContainSingle("les entrées du chargement sont conservées");
        vm.Scene!.Cleaning.KeepRolls.Should().BeFalse("la scène lue avant la modification ne la remplace pas");
    }

    [Fact]
    public async Task ModificationReussie_EffaceSeulementModificationError()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm);

        vm.SetKeepRolls(false);
        await _f.Updates.WaitForCallsAsync(1);
        _f.Updates.Fail(0, new InvalidOperationException("première erreur"));
        await _f.PumpUntilAsync(() => !vm.IsBusy);
        vm.ModificationError.Should().Be("première erreur");

        vm.SetCleanSimpleParentheses(false);
        await _f.Updates.WaitForCallsAsync(2);
        await _f.CompleteModificationAsync(vm, 1);

        vm.ModificationError.Should().BeNull();
        vm.LoadError.Should().BeNull();
        vm.Scene!.Cleaning.CleanSimpleParentheses.Should().BeFalse();
    }

    [Fact]
    public async Task ModificationEnEchec_ConserveLoadError()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        _f.Reader.Fail(0, new IOException("lecture impossible"));
        await _f.PumpUntilAsync(() => !vm.IsLoading);
        vm.LoadError.Should().Be("lecture impossible");

        vm.SetKeepRolls(false);
        await _f.Updates.WaitForCallsAsync(1);
        _f.Updates.Fail(0, new InvalidOperationException("modification impossible"));
        await _f.PumpUntilAsync(() => !vm.IsBusy);

        vm.ModificationError.Should().Be("modification impossible");
        vm.LoadError.Should().Be("lecture impossible");
        _f.Logger.Errors.Should().HaveCount(2);
    }

    [Fact]
    public async Task ExceptionModificationAvecSceneId_MessageSansIdEtLogAvecId()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm);
        var exception = SceneException.WithSceneId(
            new InvalidDataException("modification impossible."), _f.SceneId);

        vm.SetKeepRolls(false);
        await _f.Updates.WaitForCallsAsync(1);
        _f.Updates.Fail(0, exception);
        await _f.PumpUntilAsync(() => !vm.IsBusy);

        vm.ModificationError.Should().Be("modification impossible.");
        vm.ModificationError.Should().NotContain(_f.SceneId.ToString());
        var log = _f.Logger.Errors.Should().ContainSingle().Which;
        log.Message.Should().Contain(_f.SceneId.ToString());
        log.Exception.Should().BeSameAs(exception);
    }

    [Fact]
    public async Task Alias_BrouillonGardeApresEchec_RetireApresSucces()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm, s => s.Aliases[Alice.Key] = "Ancien alias");

        vm.SetAliasDraft(Alice.Key, "Nouvel alias");
        vm.SaveAlias(Alice.Key, "Nouvel alias");
        await _f.Updates.WaitForCallsAsync(1);
        _f.Updates.Fail(0, new InvalidOperationException("échec alias"));
        await _f.PumpUntilAsync(() => !vm.IsBusy);

        vm.HasAliasDraft(Alice.Key).Should().BeTrue("le texte tapé survit à l'échec");
        vm.GetAliasDraft(Alice.Key, "Ancien alias").Should().Be("Nouvel alias");

        vm.SaveAlias(Alice.Key, "Nouvel alias");
        await _f.Updates.WaitForCallsAsync(2);
        _f.Updates.Complete(1, _f.MakeScene(s => s.Aliases[Alice.Key] = "Ancien alias"));
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.PumpSingle().Should().BeTrue();

        vm.HasAliasDraft(Alice.Key).Should().BeFalse("le succès retire le brouillon");
        await _f.PumpUntilAsync(() => !vm.IsLoading);
        vm.Scene!.Aliases[Alice.Key].Should().Be("Nouvel alias");
        vm.FormatRow(vm.VisibleRows[0]).Text.Should().Contain("Nouvel alias").And.NotContain("Alice Durand");
    }

    [Fact]
    public async Task Alias_ApresEchecCancelAliasDraft_RestaureAliasSansModification()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm, s => s.Aliases[Alice.Key] = "Alias enregistré");

        vm.SetAliasDraft(Alice.Key, "Brouillon");
        vm.SaveAlias(Alice.Key, "Brouillon");
        await _f.Updates.WaitForCallsAsync(1);
        _f.Updates.Fail(0, new InvalidOperationException("échec alias"));
        await _f.PumpUntilAsync(() => !vm.IsBusy);
        vm.HasAliasDraft(Alice.Key).Should().BeTrue();

        vm.CancelAliasDraft(Alice.Key);

        vm.HasAliasDraft(Alice.Key).Should().BeFalse();
        vm.GetAliasDraft(Alice.Key, "Alias enregistré").Should().Be("Alias enregistré");
        vm.Scene!.Aliases[Alice.Key].Should().Be("Alias enregistré");
        _f.Updates.Calls.Should().Be(1, "l'annulation ne lance aucune nouvelle modification");
    }

    [Fact]
    public async Task Alias_ValeurInchangee_RetireBrouillonSansModification()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm, s => s.Aliases[Alice.Key] = "Alias connu");

        vm.SetAliasDraft(Alice.Key, "Alias connu");
        vm.SaveAlias(Alice.Key, "Alias connu");

        _f.Updates.Calls.Should().Be(0);
        vm.HasAliasDraft(Alice.Key).Should().BeFalse();
        vm.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task Filtre_RechercheDansTexteAfficheAliasCompris()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm, s => s.Aliases[Alice.Key] = "Élodie");

        vm.SearchQuery = "elodie";
        vm.VisibleRows.Should().ContainSingle();

        vm.SearchQuery = "Alice Durand";
        vm.VisibleRows.Should().BeEmpty("le vrai nom remplacé n'est plus dans le texte affiché");
    }

    [Fact]
    public async Task Filtre_LignesMasqueesSelonShowHidden()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm, s => s.ExcludedSpeakers.Add(Alice.Key));

        vm.HiddenCount.Should().Be(1);
        vm.VisibleRows.Should().BeEmpty();

        vm.ShowHidden = true;
        vm.VisibleRows.Should().ContainSingle().Which.IsHidden.Should().BeTrue();

        vm.SearchQuery = "alice";
        vm.VisibleRows.Should().ContainSingle("le nom affiché d'une ligne masquée est searchable");
    }

    [Fact]
    public async Task TitreEtSousTitre_AliasAppliques()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm, s =>
        {
            s.Title = "Visite de Alice Durand";
            s.Place = "Chez Alice Durand";
            s.Aliases[Alice.Key] = "Alicia";
        });

        vm.Title.Should().Be("Visite de Alicia");
        vm.Subtitle.Should().Contain("Chez Alicia").And.NotContain("Chez Alice Durand");
    }

    [Fact]
    public async Task ShowLinesPuisResetLines_RestaurentTexteOriginalPuisRaccourci()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm,
            entry: Fixture.Entry(1, "Il sourit (brb) et s'assoit."));

        var shortened = vm.VisibleRows.Should().ContainSingle().Which;
        shortened.Text.Should().Be("Il sourit et s'assoit.");
        shortened.IsShortened.Should().BeTrue();

        vm.ShowLines(shortened.SourceIds);
        await _f.Updates.WaitForCallsAsync(1);
        await _f.CompleteModificationAsync(vm, 0);

        var original = vm.VisibleRows.Should().ContainSingle().Which;
        original.Text.Should().Be("Il sourit (brb) et s'assoit.");
        original.IsShortened.Should().BeFalse();

        vm.ResetLines(original.SourceIds);
        await _f.Updates.WaitForCallsAsync(2);
        await _f.CompleteModificationAsync(vm, 1);

        var reset = vm.VisibleRows.Should().ContainSingle().Which;
        reset.Text.Should().Be("Il sourit et s'assoit.");
        reset.IsShortened.Should().BeTrue();
    }

    [Fact]
    public async Task SceneSupprimee_ErreurClaireSansException()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        _f.Reader.Complete(0, _f.ReadResult(null));
        await _f.PumpUntilAsync(() => !vm.IsLoading);

        vm.LoadError.Should().Be(Strings.SceneNotFoundError);
        vm.Scene.Should().BeNull();
        vm.VisibleRows.Should().BeEmpty();
    }

    [Fact]
    public async Task ExceptionLecture_ErreurMemoriseeEtJournalisee()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        _f.Reader.Fail(0, new IOException("journal illisible"));
        await _f.PumpUntilAsync(() => !vm.IsLoading);

        vm.LoadError.Should().Be("journal illisible");
        _f.Logger.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task ExceptionLectureAvecSceneId_MessageSansIdEtLogAvecId()
    {
        var exception = SceneException.WithSceneId(
            new InvalidDataException("journal illisible."), _f.SceneId);
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        _f.Reader.Fail(0, exception);
        await _f.PumpUntilAsync(() => !vm.IsLoading);

        vm.LoadError.Should().Be("journal illisible.");
        vm.LoadError.Should().NotContain(_f.SceneId.ToString());
        var log = _f.Logger.Errors.Should().ContainSingle().Which;
        log.Message.Should().Contain(_f.SceneId.ToString());
        log.Exception.Should().BeSameAs(exception);
    }

    [Fact]
    public async Task ExceptionRecalcul_ErreurAfficheeEtIsLoadingLibere()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        _f.Reader.Complete(0, _f.ReadResult(_f.MakeScene(s => s.Overrides = null!), Fixture.Entry()));
        await _f.PumpUntilAsync(() => !vm.IsLoading && vm.LoadError is not null);

        vm.LoadError.Should().NotBeNullOrWhiteSpace();
        vm.VisibleRows.Should().BeEmpty();
        _f.Logger.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task ArriveeChargementApresDispose_Ignoree()
    {
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);

        vm.Dispose();
        _f.Reader.Complete(0, _f.ReadResult(_f.MakeScene(), Fixture.Entry()));
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.Pump();

        vm.Scene.Should().BeNull();
        vm.VisibleRows.Should().BeEmpty();
        vm.LoadError.Should().BeNull();
    }

    [Fact]
    public async Task ModificationApresDispose_IgnoreeMaisExecutee()
    {
        _f.Active.ActiveSceneId = null;
        var vm = _f.CreateVm();
        vm.Start();
        await _f.Reader.WaitForCallsAsync(1);
        await _f.LoadInitialAsync(vm);
        var sceneBefore = vm.Scene;

        vm.SetKeepRolls(false);
        await _f.Updates.WaitForCallsAsync(1);
        vm.Dispose();

        var written = _f.MakeScene();
        _f.Updates.Complete(0, written);
        await _f.MainThread.WaitForPostsAsync(1);
        _f.MainThread.Pump();

        written.Cleaning.KeepRolls.Should().BeFalse("le use case déjà lancé va jusqu'au disque");
        vm.Scene.Should().BeSameAs(sceneBefore, "la continuation postée est ignorée");
        vm.ModificationError.Should().BeNull();
    }

    [Fact]
    public void DeuxScenesDeSuite_RechercheEtBrouillonsNePassentPas()
    {
        var first = _f.CreateVm();
        first.SearchQuery = "recherche";
        first.ShowHidden = true;
        first.SetAliasDraft(Alice.Key, "brouillon");
        first.Dispose();

        var second = _f.CreateVm(Guid.NewGuid(), "Autre scène");

        second.SearchQuery.Should().BeEmpty();
        second.ShowHidden.Should().BeFalse();
        second.HasAliasDraft(Alice.Key).Should().BeFalse();
        second.Title.Should().Be("Autre scène");
    }

    [Fact]
    public void OpenExport_UtiliseLeNavigateurEtLeTitreInitial()
    {
        var vm = _f.CreateVm();

        vm.OpenExport();

        _f.Navigator.OpenedExports.Should().ContainSingle()
            .Which.Should().Be((_f.SceneId, "Titre brut"));
    }
}
