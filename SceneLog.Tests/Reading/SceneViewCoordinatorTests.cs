using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using SceneLog.Domain.Repositories;
using Xunit;

namespace SceneLog.Tests.Reading;

public class SceneViewCoordinatorTests
{
    private static readonly Guid SceneA = Guid.NewGuid();
    private static readonly Guid SceneB = Guid.NewGuid();

    private static SceneEntry Entry(int id, string text = "ligne") => new(
        id,
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero).AddSeconds(id),
        SceneChannel.Say,
        null,
        new Speaker("Sandra Hall", "Cerberus"),
        text);

    private static Scene Scene(Guid id, string title = "Scène") => new()
    {
        Id = id,
        SchemaVersion = 1,
        Title = title,
        StartedAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
        Status = SceneStatus.Finished,
        EntryCount = 1,
    };

    private static SceneDisplayRow Row(int positionId) => new(
        positionId,
        IsHidden: false,
        Reason: null,
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
        SceneChannel.Say,
        "Sandra Hall",
        "ligne",
        IsPlaceChange: false,
        [positionId],
        Speaker: null);

    private static SceneEntriesPage Page(long nextOffset, params SceneEntry[] entries) => new(entries, 0, nextOffset);

    [Fact]
    public void ModificationDuringLoad_EntriesAndModificationPresent()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var load = c.BeginLoad(incremental: false);

        // La modification se termine pendant le chargement.
        var mod = c.BeginModification();
        var sceneMod = Scene(SceneA, "Modifiée");
        c.TryCompleteModification(mod, SceneA, sceneMod, out var recalcMod).Should().BeTrue();
        recalcMod.Should().NotBeNull();
        c.TryCompleteRecalc(recalcMod!, [Row(1)], out _).Should().BeTrue();

        // Les entrées du chargement sont appliquées, mais sa scène périmée ne remplace pas la modification.
        var sceneLoad = Scene(SceneA, "Périmée");
        var apply = c.TryCompleteLoad(load, SceneA, Page(10, Entry(1), Entry(2)), [], sceneLoad, out var recalcLoad);
        apply.Should().Be(LoadApply.Applied);
        recalcLoad.Should().NotBeNull();
        c.TryCompleteRecalc(recalcLoad!, [Row(1), Row(2)], out _).Should().BeTrue();

        c.Entries.Select(e => e.Id).Should().Equal(1, 2);
        c.Scene.Should().BeSameAs(sceneMod);
        c.Rows.Select(r => r.PositionId).Should().Equal(1, 2);
    }

    [Fact]
    public void LoadWithoutNewEntryDuringModification_ModificationDisplayed()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);

        var first = c.BeginLoad(incremental: false);
        c.TryCompleteLoad(first, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalc1);
        c.TryCompleteRecalc(recalc1!, [Row(1)], out _).Should().BeTrue();

        var mod = c.BeginModification();
        var refresh = c.BeginLoad(incremental: true);
        var apply = c.TryCompleteLoad(refresh, SceneA, Page(10), [], Scene(SceneA), out var recalcRefresh);
        apply.Should().Be(LoadApply.NothingNew);
        recalcRefresh.Should().BeNull();

        var sceneMod = Scene(SceneA, "Modifiée");
        c.TryCompleteModification(mod, SceneA, sceneMod, out var recalcMod).Should().BeTrue();
        c.TryCompleteRecalc(recalcMod!, [Row(1)], out _).Should().BeTrue();

        c.Scene.Should().BeSameAs(sceneMod);
        c.Rows.Should().HaveCount(1);
        c.Entries.Select(e => e.Id).Should().Equal(1);
    }

    [Fact]
    public void ModificationDuringFinalRefresh_NothingMissing()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var first = c.BeginLoad(incremental: false);
        c.TryCompleteLoad(first, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalc1);
        c.TryCompleteRecalc(recalc1!, [Row(1)], out _).Should().BeTrue();

        // Le dernier rafraîchissement est en vol pendant l'arrêt.
        var finalRefresh = c.BeginLoad(incremental: true);

        // Une modification se termine pendant ce rafraîchissement.
        var mod = c.BeginModification();
        var sceneMod = Scene(SceneA, "Modifiée");
        c.TryCompleteModification(mod, SceneA, sceneMod, out var recalcMod).Should().BeTrue();
        c.TryCompleteRecalc(recalcMod!, [Row(1)], out _).Should().BeTrue();

        // Le rafraîchissement apporte le dernier message : rien ne doit manquer.
        var apply = c.TryCompleteLoad(finalRefresh, SceneA, Page(20, Entry(2)), [], Scene(SceneA), out var recalcFinal);
        apply.Should().Be(LoadApply.Applied);
        c.TryCompleteRecalc(recalcFinal!, [Row(1), Row(2)], out _).Should().BeTrue();

        c.Entries.Select(e => e.Id).Should().Equal(1, 2);
        c.Scene.Should().BeSameAs(sceneMod);
        c.Rows.Select(r => r.PositionId).Should().Equal(1, 2);
    }

    [Fact]
    public void TwoRecalcs_OnlyLastApplied()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var mod = c.BeginModification();
        c.TryCompleteModification(mod, SceneA, Scene(SceneA), out var recalcMod).Should().BeTrue();

        var r1 = c.BeginRecalc();
        var r2 = c.BeginRecalc();
        r1.Should().NotBeNull();
        r2.Should().NotBeNull();

        c.TryCompleteRecalc(r1!, [Row(1)], out _).Should().BeFalse();
        c.TryCompleteRecalc(r2!, [Row(2)], out _).Should().BeTrue();

        c.Rows.Select(r => r.PositionId).Should().Equal(2);
    }

    [Fact]
    public void SceneChangeDuringRecalc_ResultDiscarded()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var mod = c.BeginModification();
        c.TryCompleteModification(mod, SceneA, Scene(SceneA), out _).Should().BeTrue();
        var recalc = c.BeginRecalc();
        recalc.Should().NotBeNull();

        c.OpenScene(SceneB);

        c.TryCompleteRecalc(recalc!, [Row(1)], out _).Should().BeFalse();
        c.Rows.Should().BeEmpty();
        c.SceneId.Should().Be(SceneB);
    }

    [Fact]
    public void StaleLoad_Discarded()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var old = c.BeginLoad(incremental: false);
        var newer = c.BeginLoad(incremental: false);

        var apply = c.TryCompleteLoad(old, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalc);
        apply.Should().Be(LoadApply.Stale);
        recalc.Should().BeNull();
        c.Entries.Should().BeEmpty();

        apply = c.TryCompleteLoad(newer, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out recalc);
        apply.Should().Be(LoadApply.Applied);
    }

    [Fact]
    public void LoadApplied_NoScrollBeforeRecalcEnds()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var load = c.BeginLoad(incremental: false);

        // Le chargement mémorise la demande de suivi sans la consommer.
        var apply = c.TryCompleteLoad(load, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalc);
        apply.Should().Be(LoadApply.Applied);
        c.RequestFollowBottom();
        c.FollowBottomRequested.Should().BeTrue();
        c.Rows.Should().BeEmpty();

        // C'est le recalcul appliqué qui consomme la demande et déclenche le défilement.
        c.TryCompleteRecalc(recalc!, [Row(1)], out var follow).Should().BeTrue();
        follow.Should().BeTrue();
        c.FollowBottomRequested.Should().BeFalse();
    }

    [Fact]
    public void LoadThenModificationBeforeRecalcEnds_FollowKept()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var load = c.BeginLoad(incremental: false);
        c.TryCompleteLoad(load, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalcLoad);
        c.RequestFollowBottom();

        // Si la modification termine avant le recalcul du chargement, celui-ci est remplacé et la demande conservée.
        var mod = c.BeginModification();
        c.TryCompleteModification(mod, SceneA, Scene(SceneA, "Modifiée"), out var recalcMod).Should().BeTrue();

        c.TryCompleteRecalc(recalcLoad!, [Row(1)], out var followStale).Should().BeFalse();
        followStale.Should().BeFalse();
        c.FollowBottomRequested.Should().BeTrue();

        c.TryCompleteRecalc(recalcMod!, [Row(1)], out var follow).Should().BeTrue();
        follow.Should().BeTrue();
        c.FollowBottomRequested.Should().BeFalse();
    }

    [Fact]
    public void ModificationOnly_NoScroll()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var load = c.BeginLoad(incremental: false);
        c.TryCompleteLoad(load, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalcLoad);
        c.TryCompleteRecalc(recalcLoad!, [Row(1)], out _).Should().BeTrue();

        var mod = c.BeginModification();
        c.TryCompleteModification(mod, SceneA, Scene(SceneA, "Modifiée"), out var recalcMod).Should().BeTrue();
        c.TryCompleteRecalc(recalcMod!, [Row(1)], out var follow).Should().BeTrue();
        follow.Should().BeFalse();
    }

    [Fact]
    public void SceneChange_ClearsFollowRequest()
    {
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var load = c.BeginLoad(incremental: false);
        c.TryCompleteLoad(load, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalc);
        c.RequestFollowBottom();

        c.OpenScene(SceneB);

        c.FollowBottomRequested.Should().BeFalse();
        c.TryCompleteRecalc(recalc!, [Row(1)], out var follow).Should().BeFalse();
        follow.Should().BeFalse();
    }

    [Fact]
    public void LoadStartedAfterModificationBegan_DoesNotReplaceScene()
    {
        // Le chargement commence après la modification mais lit le disque avant son écriture : sa scène périmée ne doit pas gagner.
        var c = new SceneViewCoordinator();
        c.OpenScene(SceneA);
        var first = c.BeginLoad(incremental: false);
        c.TryCompleteLoad(first, SceneA, Page(10, Entry(1)), [], Scene(SceneA), out var recalc1);
        c.TryCompleteRecalc(recalc1!, [Row(1)], out _).Should().BeTrue();

        var mod = c.BeginModification();
        var load = c.BeginLoad(incremental: true);

        var sceneMod = Scene(SceneA, "Modifiée");
        c.TryCompleteModification(mod, SceneA, sceneMod, out _).Should().BeTrue();

        // Les nouvelles entrées du chargement sont appliquées, mais sa scène périmée est ignorée.
        var apply = c.TryCompleteLoad(load, SceneA, Page(20, Entry(2)), [], Scene(SceneA, "Périmée"), out _);
        apply.Should().Be(LoadApply.Applied);
        c.Entries.Select(e => e.Id).Should().Equal(1, 2);
        c.Scene.Should().BeSameAs(sceneMod);
    }
}
