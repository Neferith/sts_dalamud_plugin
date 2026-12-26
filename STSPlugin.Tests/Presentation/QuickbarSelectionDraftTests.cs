using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de l'enregistrement groupé des actions cochées.</summary>
public sealed class QuickbarSelectionDraftTests
{
    private static readonly string[] All = ["attaque", "defense", "discretion"];

    private readonly CharacterStore _store = new();
    private readonly QueuedMainThread _main = new();
    private readonly FakeUpdate _update = new();
    private readonly CharacterEditor _editor;
    private readonly QuickbarSelectionDraft _draft;

    /// <summary>Prépare une fiche affichant toutes les actions.</summary>
    public QuickbarSelectionDraftTests()
    {
        _store.SetAll([new Character { Name = "Aldric" }]);
        _editor = new CharacterEditor(_store, _main.Run);
        _draft = new QuickbarSelectionDraft(_editor, () => _update);
    }

    private Character Stored => _store.All[0];

    /// <summary>Un clic s'affiche tout de suite, avant tout enregistrement.</summary>
    [Fact]
    public void Toggle_SAfficheAvantLEnregistrement()
    {
        _draft.HasPending.Should().BeFalse();
        _draft.Get(Stored).Should().BeEmpty();

        _draft.Toggle(Stored, All, "defense");

        _draft.Get(Stored).Should().Equal("attaque", "discretion");
        _draft.HasPending.Should().BeTrue();
        Stored.QuickbarActionIds.Should().BeEmpty();
        _update.Saved.Should().BeEmpty();
    }

    /// <summary>Un changement est enregistré une fois, puis le brouillon se vide.</summary>
    [Fact]
    public async Task Update_EnregistreUneFoisPuisSeVide()
    {
        _draft.Toggle(Stored, All, "defense");

        _draft.Update();
        await _main.RunNextAsync();
        _draft.Update();
        _draft.Update();

        _draft.HasPending.Should().BeFalse();
        _editor.IsBusy.Should().BeFalse();
        Stored.QuickbarActionIds.Should().Equal("attaque", "discretion");
        _update.Saved.Should().ContainSingle();
    }

    /// <summary>Les clics faits pendant un enregistrement partent ensemble au suivant.</summary>
    [Fact]
    public async Task Update_ClicsPendantUnEnregistrement_PartentEnsemble()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _update.Gate = gate.Task;
        _draft.Toggle(Stored, All, "defense");
        _draft.Update();

        _draft.CanEdit(Stored).Should().BeTrue();
        _draft.Toggle(Stored, All, "attaque");
        _draft.Toggle(Stored, All, "defense");
        _draft.Update();
        _draft.Get(Stored).Should().Equal("defense", "discretion");

        gate.SetResult();
        await _main.RunNextAsync();
        _draft.Get(Stored).Should().Equal("defense", "discretion");
        _draft.Update();
        await _main.RunNextAsync();
        _draft.Update();

        _update.Saved.Should().HaveCount(2);
        _update.Saved[1].Should().Equal("defense", "discretion");
        Stored.QuickbarActionIds.Should().Equal("defense", "discretion");
        _draft.HasPending.Should().BeFalse();
    }

    /// <summary>Un échec revient à la sélection enregistrée et laisse l'erreur affichable.</summary>
    [Fact]
    public async Task Update_Echec_RevientALaSelectionEnregistree()
    {
        _update.Error = new InvalidOperationException("Site injoignable.");
        _draft.Toggle(Stored, All, "defense");

        _draft.Update();
        await _main.RunNextAsync();
        _draft.Update();

        _draft.HasPending.Should().BeFalse();
        _draft.Get(Stored).Should().BeEmpty();
        _editor.Error.Should().Be("Site injoignable.");
        _editor.IsBusy.Should().BeFalse();
    }

    /// <summary>Les cases attendent la fin d'une autre modification de fiche.</summary>
    [Fact]
    public async Task CanEdit_AutreModificationEnCours_Refuse()
    {
        _draft.CanEdit(Stored).Should().BeTrue();
        _editor.TryRun(Stored.Id, _ => Task.FromResult<string?>(null));

        _draft.CanEdit(Stored).Should().BeFalse();
        _draft.Toggle(Stored, All, "defense");
        _draft.HasPending.Should().BeFalse();

        await _main.RunNextAsync();
        _draft.CanEdit(Stored).Should().BeTrue();
    }

    /// <summary>Une fiche disparue abandonne ses changements.</summary>
    [Fact]
    public void Update_FicheDisparue_Abandonne()
    {
        _draft.Toggle(Stored, All, "defense");
        _store.SetAll([]);

        _draft.Update();

        _draft.HasPending.Should().BeFalse();
        _update.Saved.Should().BeEmpty();
    }

    private sealed class FakeUpdate : IUpdateCharacterUseCase
    {
        public List<List<string>> Saved { get; } = [];

        public Task Gate { get; set; } = Task.CompletedTask;

        public Exception? Error { get; set; }

        public async Task ExecuteAsync(Character character)
        {
            Saved.Add(character.QuickbarActionIds.ToList());
            await Gate;
            if (Error is not null)
                throw Error;
        }
    }
}
