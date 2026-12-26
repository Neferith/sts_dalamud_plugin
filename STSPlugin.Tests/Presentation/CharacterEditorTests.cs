using FluentAssertions;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de modification sur copie et de completion sur le fil principal.</summary>
public sealed class CharacterEditorTests
{
    /// <summary>Une fiche absente est refusée sans démarrer l'opération.</summary>
    [Fact]
    public void TryRun_FicheAbsente_RetourneFalseSansOperation()
    {
        var store = new CharacterStore();
        var editor = new CharacterEditor(store, action => action());
        var called = false;

        var result = editor.TryRun(Guid.NewGuid(), _ =>
        {
            called = true;
            return Task.FromResult<string?>(null);
        });

        result.Should().BeFalse();
        called.Should().BeFalse();
        editor.IsBusy.Should().BeFalse();
    }

    /// <summary>Un succès remplace la copie et libère busy sur le fil principal.</summary>
    [Fact]
    public async Task TryRun_Succes_RemplaceLaCopieSurMainPuisLibereBusy()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Character? copy = null;
        int? operationThreadId = null;

        var result = editor.TryRun(original.Id, character =>
        {
            copy = character;
            operationThreadId = Environment.CurrentManagedThreadId;
            started.SetResult(true);
            return finish.Task;
        });

        result.Should().BeTrue();
        editor.IsBusy.Should().BeTrue();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var copied = copy!;
        copied.Should().NotBeSameAs(original);
        operationThreadId.Should().NotBe(main.MainThreadId);
        store.All[0].Should().BeSameAs(original);
        editor.IsBusy.Should().BeTrue();

        copied.Name = "Updated";
        finish.SetResult(null);
        await main.DrainOneAsync();

        store.All[0].Should().BeSameAs(copied);
        store.All[0].Name.Should().Be("Updated");
        original.Name.Should().Be("Original");
        editor.IsBusy.Should().BeFalse();
        main.CompletionThreadId.Should().Be(main.MainThreadId);
    }

    /// <summary>Un refus conserve l'original et expose son motif sur le fil principal.</summary>
    [Fact]
    public async Task TryRun_Refus_PreserveOriginalEtExposeErreurSurMain()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);

        var result = editor.TryRun(original.Id, copy =>
        {
            copy.Name = "Changed";
            return Task.FromResult<string?>("refus");
        });
        await main.DrainOneAsync();

        result.Should().BeTrue();
        store.All[0].Should().BeSameAs(original);
        store.All[0].Name.Should().Be("Original");
        editor.Error.Should().Be("refus");
        editor.ErrorCharacterId.Should().Be(original.Id);
        editor.IsBusy.Should().BeFalse();
        main.CompletionThreadId.Should().Be(main.MainThreadId);
    }

    /// <summary>Une exception conserve l'original, expose son message et libère busy.</summary>
    [Fact]
    public async Task TryRun_Exception_PreserveOriginalEtLibereBusySurMain()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);

        var result = editor.TryRun(original.Id, copy =>
        {
            copy.Name = "Changed";
            throw new InvalidOperationException("boom");
        });
        await main.DrainOneAsync();

        result.Should().BeTrue();
        store.All[0].Should().BeSameAs(original);
        store.All[0].Name.Should().Be("Original");
        editor.Error.Should().Be("boom");
        editor.ErrorCharacterId.Should().Be(original.Id);
        editor.IsBusy.Should().BeFalse();
        main.CompletionThreadId.Should().Be(main.MainThreadId);
    }

    /// <summary>Un second appel pendant une opération est refusé.</summary>
    [Fact]
    public async Task TryRun_PendantOperation_RefuseSecondAppel()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCalled = false;

        editor.TryRun(original.Id, _ =>
        {
            started.SetResult(true);
            return finish.Task;
        }).Should().BeTrue();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var secondResult = editor.TryRun(original.Id, _ =>
        {
            secondCalled = true;
            return Task.FromResult<string?>(null);
        });

        secondResult.Should().BeFalse();
        secondCalled.Should().BeFalse();
        editor.IsBusy.Should().BeTrue();

        finish.SetResult(null);
        await main.DrainOneAsync();
        editor.IsBusy.Should().BeFalse();

        editor.TryRun(original.Id, _ => Task.FromResult<string?>(null)).Should().BeTrue();
        await main.DrainOneAsync();
    }

    /// <summary>Deux appelants simultanés ne démarrent qu'une seule opération.</summary>
    [Fact]
    public async Task TryRun_AppelsSimultanes_NAccepteQuUneOperation()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);
        using var barrier = new Barrier(2);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var operationCount = 0;

        Task<bool> CallEditor() => Task.Run(() =>
        {
            barrier.SignalAndWait();
            return editor.TryRun(original.Id, _ =>
            {
                Interlocked.Increment(ref operationCount);
                started.TrySetResult(true);
                return finish.Task;
            });
        });

        var results = await Task.WhenAll(CallEditor(), CallEditor())
            .WaitAsync(TimeSpan.FromSeconds(5));

        results.Count(result => result).Should().Be(1);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        operationCount.Should().Be(1);

        finish.SetResult(null);
        await main.DrainOneAsync();
        editor.IsBusy.Should().BeFalse();
    }

    /// <summary>ClearError efface le message et l'identifiant de la fiche en erreur.</summary>
    [Fact]
    public async Task ClearError_ApresRefus_EffaceErreurEtCharacterId()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);
        editor.TryRun(original.Id, _ => Task.FromResult<string?>("refus"));
        await main.DrainOneAsync();

        editor.ClearError();

        editor.Error.Should().BeNull();
        editor.ErrorCharacterId.Should().BeNull();
        store.All[0].Should().BeSameAs(original);
        editor.IsBusy.Should().BeFalse();
    }

    /// <summary>Une opération acceptée efface immédiatement l'erreur précédente.</summary>
    [Fact]
    public async Task TryRun_OperationAcceptee_EffaceErreurPrecedente()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);
        editor.TryRun(original.Id, _ => Task.FromResult<string?>("refus"));
        await main.DrainOneAsync();
        editor.Error.Should().Be("refus");
        var finish = new TaskCompletionSource<string?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var accepted = editor.TryRun(original.Id, _ => finish.Task);

        try
        {
            accepted.Should().BeTrue();
            editor.Error.Should().BeNull();
            editor.ErrorCharacterId.Should().BeNull();
        }
        finally
        {
            finish.SetResult(null);
            await main.DrainOneAsync();
        }
    }

    /// <summary>Un succès prévient l'appelant une fois la fiche remplacée, un refus ne le prévient pas.</summary>
    [Fact]
    public async Task TryRun_OnSuccess_AppeleSeulementApresUnSucces()
    {
        var original = new Character { Id = Guid.NewGuid(), Name = "Original" };
        var store = new CharacterStore();
        store.SetAll([original]);
        var main = new FakeMainThread();
        var editor = new CharacterEditor(store, main.Run);
        string? nameAtSuccess = null;

        editor.TryRun(original.Id, _ => Task.FromResult<string?>("refus"), () => nameAtSuccess = "appelé");
        await main.DrainOneAsync();
        nameAtSuccess.Should().BeNull();

        editor.TryRun(
            original.Id,
            copy =>
            {
                copy.Name = "Updated";
                return Task.FromResult<string?>(null);
            },
            () => nameAtSuccess = store.All[0].Name);
        await main.DrainOneAsync();
        nameAtSuccess.Should().Be("Updated");
    }

    private sealed class FakeMainThread
    {
        private readonly Queue<Action> _actions = new();
        private readonly SemaphoreSlim _actionAvailable = new(0);
        private readonly BlockingCollection<TaskCompletionSource<bool>> _drains = new();
        private readonly ManualResetEventSlim _ready = new();

        public FakeMainThread()
        {
            var thread = new Thread(() =>
            {
                MainThreadId = Environment.CurrentManagedThreadId;
                _ready.Set();
                foreach (var drain in _drains.GetConsumingEnumerable())
                {
                    _actionAvailable.Wait();
                    Action action;
                    lock (_actions)
                        action = _actions.Dequeue();
                    CompletionThreadId = Environment.CurrentManagedThreadId;
                    try
                    {
                        action();
                        drain.SetResult(true);
                    }
                    catch (Exception ex)
                    {
                        drain.SetException(ex);
                    }
                }
            })
            {
                IsBackground = true,
            };
            thread.Start();
            _ready.Wait(TimeSpan.FromSeconds(5));
        }

        public int MainThreadId { get; private set; }
        public int? CompletionThreadId { get; private set; }

        public void Run(Action action)
        {
            lock (_actions)
                _actions.Enqueue(action);
            _actionAvailable.Release();
        }

        public Task DrainOneAsync()
        {
            var drain = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _drains.Add(drain);
            return drain.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
