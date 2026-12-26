using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using STSPlugin.CharacterUseCases;
using Xunit;
using CharacterModel = Sts.Domain.Character.Character;

namespace STSPlugin.Tests.UseCase.Character;

/// <summary>Tests des actions personnalisées et des actions affichées.</summary>
public sealed class CustomActionUseCaseTests
{
    /// <summary>Une action créée rejoint la sélection dans le même enregistrement.</summary>
    [Fact]
    public async Task Create_SelectionRemplie_AjouteLActionEnUnSeulEnregistrement()
    {
        var repository = new RecordingRepository();
        var character = new CharacterModel { QuickbarActionIds = ["attaque"] };

        var created = await new DefaultCreateCustomActionUseCase(repository)
            .ExecuteAsync(character, " Tir de barrage ", ["attaque"]);

        created.Name.Should().Be("Tir de barrage");
        repository.SavedSelections.Should().ContainSingle()
            .Which.Should().Equal("attaque", created.Id);
    }

    /// <summary>Une sélection vide affiche déjà tout et reste vide.</summary>
    [Fact]
    public async Task Create_SelectionVide_ResteVide()
    {
        var repository = new RecordingRepository();
        var character = new CharacterModel();

        await new DefaultCreateCustomActionUseCase(repository).ExecuteAsync(character, "Tir", []);

        repository.SavedSelections.Should().ContainSingle().Which.Should().BeEmpty();
    }

    /// <summary>Une action supprimée quitte la sélection dans le même enregistrement.</summary>
    [Fact]
    public async Task Delete_ActionCochee_QuitteLaSelection()
    {
        var repository = new RecordingRepository();
        var character = new CharacterModel
        {
            CustomActions = [new RollAction { Id = "tir", Name = "Tir" }],
            QuickbarActionIds = ["attaque", "tir"],
        };

        await new DefaultDeleteCustomActionUseCase(repository).ExecuteAsync(character, "tir");

        character.CustomActions.Should().BeEmpty();
        repository.SavedSelections.Should().ContainSingle().Which.Should().Equal("attaque");
    }

    /// <summary>Une sélection dont aucune action n'existe plus affiche toutes les actions.</summary>
    [Fact]
    public void GetActions_IdentifiantsInconnusSeulement_AfficheTout()
    {
        var useCase = new DefaultGetActionsForCharacterUseCase(new FakeActionRepository());

        useCase.Execute(new CharacterModel { QuickbarActionIds = ["disparue"] })
            .Select(action => action.Id).Should().Equal("attaque", "defense");
        useCase.Execute(new CharacterModel { QuickbarActionIds = ["disparue", "defense"] })
            .Select(action => action.Id).Should().Equal("defense");
    }

    private sealed class FakeActionRepository : ActionRepository
    {
        private readonly List<RollAction> _actions =
            [new() { Id = "attaque", Name = "Attaque" }, new() { Id = "defense", Name = "Défense" }];

        public IReadOnlyList<RollAction> GetAll() => _actions;

        public RollAction? GetById(string id) => _actions.FirstOrDefault(action => action.Id == id);
    }

    private sealed class RecordingRepository : ICharacterRepository
    {
        public List<List<string>> SavedSelections { get; } = [];

        public Task SaveAsync(CharacterModel character)
        {
            SavedSelections.Add([.. character.QuickbarActionIds]);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CharacterModel>> GetAllAsync() => throw new NotSupportedException();

        public Task<IReadOnlyList<CharacterModel>> GetByUserIdAsync(Guid userId) => throw new NotSupportedException();

        public Task<CharacterModel?> GetByIdAsync(Guid id) => throw new NotSupportedException();

        public Task DeleteAsync(Guid id) => throw new NotSupportedException();
    }
}
