using System;
using System.Threading.Tasks;
using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests d'un travail en arrière-plan.</summary>
public sealed class BackgroundOperationTests
{
    private readonly QueuedMainThread _main = new();
    private readonly BackgroundOperation _operation;

    /// <summary>Prépare l'opération.</summary>
    public BackgroundOperationTests()
    {
        _operation = new BackgroundOperation(_main.Run);
    }

    /// <summary>Le résultat est appliqué sur le fil principal, puis l'opération est libre.</summary>
    [Fact]
    public async Task TryRun_Succes_AppliqueSurLeFilPrincipalPuisLibere()
    {
        var busyDuringResult = false;
        var applied = false;

        _operation.TryRun(() => Task.FromResult<Action>(() =>
        {
            applied = true;
            busyDuringResult = _operation.IsBusy;
        })).Should().BeTrue();
        _operation.IsBusy.Should().BeTrue();
        applied.Should().BeFalse();
        await _main.RunNextAsync();

        applied.Should().BeTrue();
        busyDuringResult.Should().BeTrue();
        _operation.IsBusy.Should().BeFalse();
        _operation.Error.Should().BeNull();
    }

    /// <summary>Un second travail est refusé pendant le premier.</summary>
    [Fact]
    public async Task TryRun_PendantUnTravail_Refuse()
    {
        var called = false;
        _operation.TryRun(() => Task.FromResult<Action>(() => { }));

        _operation.TryRun(() =>
        {
            called = true;
            return Task.FromResult<Action>(() => { });
        }).Should().BeFalse();

        await _main.RunNextAsync();
        called.Should().BeFalse();
    }

    /// <summary>Une exception libère l'opération, et son message est effacé par l'essai suivant.</summary>
    [Fact]
    public async Task TryRun_Exception_LibereEtGardeLeMessage()
    {
        _operation.TryRun(() => throw new InvalidOperationException("Fichier illisible."));
        await _main.RunNextAsync();

        _operation.IsBusy.Should().BeFalse();
        _operation.Error.Should().Be("Fichier illisible.");

        _operation.TryRun(() => Task.FromResult<Action>(() => { }));
        _operation.Error.Should().BeNull();
        await _main.RunNextAsync();
    }
}
