using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.User;
using STSPlugin.CharacterUseCases;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du rechargement, de la création et de la suppression des fiches.</summary>
public sealed class CharacterRosterTests
{
    private readonly CharacterStore _store = new();
    private readonly QueuedMainThread _main = new();
    private readonly FakeGetAll _getAll = new();
    private readonly FakeCreate _create = new();
    private readonly FakeDelete _delete = new();
    private readonly FakeSetActive _setActive;
    private readonly CharacterRoster _roster;

    /// <summary>Prépare la liste avec ses fakes.</summary>
    public CharacterRosterTests()
    {
        _setActive = new FakeSetActive(_store);
        _roster = new CharacterRoster(
            _store, _main.Run, () => _getAll, () => _create, () => _delete, () => _setActive);
    }

    /// <summary>Un rechargement occupe la liste jusqu'à son retour sur le fil principal.</summary>
    [Fact]
    public async Task Reload_Succes_OccupePuisLibere()
    {
        _roster.IsBusy.Should().BeFalse();

        _roster.Reload().Should().BeTrue();
        _roster.IsBusy.Should().BeTrue();
        await _main.RunNextAsync();

        _getAll.Calls.Should().Be(1);
        _roster.IsBusy.Should().BeFalse();
        _roster.ReloadError.Should().BeNull();
    }

    /// <summary>Un échec de rechargement est affichable, puis effacé par l'essai suivant.</summary>
    [Fact]
    public async Task Reload_Echec_GardeLErreurJusquAuProchainEssai()
    {
        _getAll.Error = new InvalidOperationException("Site injoignable.");
        _roster.Reload();
        await _main.RunNextAsync();

        _roster.ReloadError.Should().Be("Site injoignable.");
        _roster.IsBusy.Should().BeFalse();

        _getAll.Error = null;
        _roster.Reload().Should().BeTrue();
        _roster.ReloadError.Should().BeNull();
        await _main.RunNextAsync();
    }

    /// <summary>Une seule opération est acceptée à la fois.</summary>
    [Fact]
    public async Task Operations_PendantUneAutre_SontRefusees()
    {
        _roster.Reload();

        _roster.Reload().Should().BeFalse();
        _roster.Create("Ysolde", () => { }).Should().BeFalse();
        _roster.Delete(Guid.NewGuid(), () => { }).Should().BeFalse();

        await _main.RunNextAsync();
        _create.Names.Should().BeEmpty();
        _delete.Ids.Should().BeEmpty();
    }

    /// <summary>Une création réussie prévient la vue et recharge la liste.</summary>
    [Fact]
    public async Task Create_Succes_PrevientEtRecharge()
    {
        var created = false;

        _roster.Create("Ysolde", () => created = true).Should().BeTrue();
        created.Should().BeFalse();
        await _main.RunNextAsync();

        created.Should().BeTrue();
        _create.Names.Should().Equal("Ysolde");
        _getAll.Calls.Should().Be(1);
        _roster.CreateError.Should().BeNull();
        _roster.IsBusy.Should().BeFalse();
    }

    /// <summary>Une limite atteinte est affichée et le nom saisi est conservé.</summary>
    [Fact]
    public async Task Create_LimiteAtteinte_AfficheLErreurSansPrevenir()
    {
        _create.Result = new CreateCharacterResult(null, CreateCharacterError.LimitReached);
        var created = false;

        _roster.Create("Ysolde", () => created = true);
        await _main.RunNextAsync();

        created.Should().BeFalse();
        _roster.CreateError.Should().Be("Limite de fiches atteinte.");
        _getAll.Calls.Should().Be(0);
    }

    /// <summary>L'erreur du site est affichée telle quelle.</summary>
    [Fact]
    public async Task Create_RefusDuSite_AfficheLErreurTelleQuelle()
    {
        _create.Error = new InvalidOperationException("Vous avez déjà une fiche.");
        var created = false;

        _roster.Create("Ysolde", () => created = true);
        await _main.RunNextAsync();

        created.Should().BeFalse();
        _roster.CreateError.Should().Be("Vous avez déjà une fiche.");
        _roster.IsBusy.Should().BeFalse();
    }

    /// <summary>Une fiche créée sans rechargement possible n'est pas annoncée comme un échec de création.</summary>
    [Fact]
    public async Task Create_RechargementImpossible_AnnonceLaFicheCreee()
    {
        _getAll.Error = new InvalidOperationException("Site injoignable.");
        var created = false;

        _roster.Create("Ysolde", () => created = true);
        await _main.RunNextAsync();

        created.Should().BeTrue();
        _roster.CreateError.Should().BeNull();
        _roster.ReloadError.Should().Be(
            "La fiche est créée, mais la liste n'a pas été rechargée. Site injoignable.");
    }

    /// <summary>Une suppression retire la fiche de la liste et garde le personnage actif s'il en est un autre.</summary>
    [Fact]
    public async Task Delete_FicheInactive_LaRetireEtGardeLActif()
    {
        var (active, other) = StoreTwoCharacters();
        var deleted = false;

        _roster.Delete(other.Id, () => deleted = true).Should().BeTrue();
        _store.All.Should().HaveCount(2);
        await _main.RunNextAsync();

        deleted.Should().BeTrue();
        _delete.Ids.Should().Equal(other.Id);
        _store.All.Should().Equal(active);
        _store.Active.Should().BeSameAs(active);
    }

    /// <summary>La suppression du personnage actif le désélectionne.</summary>
    [Fact]
    public async Task Delete_FicheActive_LaDeselectionne()
    {
        var (active, other) = StoreTwoCharacters();

        _roster.Delete(active.Id, () => { });
        await _main.RunNextAsync();

        _store.All.Should().Equal(other);
        _store.Active.Should().BeNull();
        _setActive.Cleared.Should().BeTrue();
    }

    /// <summary>Une suppression refusée ne change rien et garde l'erreur jusqu'à son effacement.</summary>
    [Fact]
    public async Task Delete_Echec_NeChangeRienEtAfficheLErreur()
    {
        var (active, other) = StoreTwoCharacters();
        _delete.Error = new InvalidOperationException("Site injoignable.");
        var deleted = false;

        _roster.Delete(active.Id, () => deleted = true);
        await _main.RunNextAsync();

        deleted.Should().BeFalse();
        _store.All.Should().Equal(active, other);
        _store.Active.Should().BeSameAs(active);
        _roster.DeleteError.Should().Be("Site injoignable.");
        _roster.IsBusy.Should().BeFalse();

        _roster.ClearDeleteError();
        _roster.DeleteError.Should().BeNull();
    }

    private (Character Active, Character Other) StoreTwoCharacters()
    {
        var active = new Character { Id = Guid.NewGuid(), Name = "Aldric" };
        var other = new Character { Id = Guid.NewGuid(), Name = "Ysolde" };
        _store.SetAll([active, other]);
        _store.SetActive(active.Id);
        return (active, other);
    }

    /// <summary>File d'actions que le test exécute lui-même, comme le fil du jeu.</summary>
    private sealed class QueuedMainThread
    {
        private readonly ConcurrentQueue<Action> _actions = new();
        private readonly SemaphoreSlim _available = new(0);

        public void Run(Action action)
        {
            _actions.Enqueue(action);
            _available.Release();
        }

        public async Task RunNextAsync()
        {
            (await _available.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeTrue("une action est attendue");
            _actions.TryDequeue(out var action).Should().BeTrue();
            action!();
        }
    }

    private sealed class FakeGetAll : IGetAllCharactersUseCase
    {
        public int Calls { get; private set; }

        public Exception? Error { get; set; }

        public Task<IReadOnlyList<Character>> ExecuteAsync()
        {
            Calls++;
            return Error is null
                ? Task.FromResult<IReadOnlyList<Character>>([])
                : Task.FromException<IReadOnlyList<Character>>(Error);
        }
    }

    private sealed class FakeCreate : ICreateCharacterUseCase
    {
        public List<string> Names { get; } = [];

        public Exception? Error { get; set; }

        public CreateCharacterResult Result { get; set; } = new(new Character(), null);

        public Task<CreateCharacterResult> ExecuteAsync(string name, RankKey rank, Guid? userId, UserRole role)
        {
            rank.Should().Be(RankKey.Novice);
            userId.Should().BeNull();
            Names.Add(name);
            return Error is null ? Task.FromResult(Result) : Task.FromException<CreateCharacterResult>(Error);
        }
    }

    private sealed class FakeDelete : IDeleteCharacterUseCase
    {
        public List<Guid> Ids { get; } = [];

        public Exception? Error { get; set; }

        public Task ExecuteAsync(Guid id)
        {
            Ids.Add(id);
            return Error is null ? Task.CompletedTask : Task.FromException(Error);
        }
    }

    private sealed class FakeSetActive(CharacterStore store) : SetActiveCharacterUseCase
    {
        public bool Cleared { get; private set; }

        public void Execute(Character? character)
        {
            Cleared = character is null;
            store.SetActive(character?.Id);
        }
    }
}
