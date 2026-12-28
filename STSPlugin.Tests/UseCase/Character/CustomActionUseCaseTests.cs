using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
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
            .ExecuteAsync(character, " Tir de barrage ", Details("attaque", ("type_attaque", "a_distance")));

        created.Name.Should().Be("Tir de barrage");
        repository.SavedSelections.Should().ContainSingle()
            .Which.Should().Equal("attaque", created.Id);
    }

    /// <summary>
    /// L'action est enregistrée aux deux formats. Relue après un enregistrement par la 25.5,
    /// qui ne garde que les contextes, elle décrit toujours le même jet.
    /// </summary>
    [Fact]
    public async Task Create_LisibleParLa255EtApres()
    {
        var character = new CharacterModel();
        var details = Details("attaque", ("type_attaque", "a_distance"), ("surprise", "non"));

        await new DefaultCreateCustomActionUseCase(new RecordingRepository()).ExecuteAsync(character, "Tir", details);

        var saved = JsonNode.Parse(JsonSerializer.Serialize(character, JsonSerializerOptions.Web))!;
        Reload(saved).Details.Should().BeEquivalentTo(details);

        saved["customActions"]![0]!.AsObject().Remove("details").Should().BeTrue();
        var formerVersion = Reload(saved);
        formerVersion.Contexts.Should().BeEquivalentTo("attaque", "attaque_distance");
        formerVersion.ResolveDetails().Should().BeEquivalentTo([details]);

        static RollAction Reload(JsonNode json)
            => json.Deserialize<CharacterModel>(JsonSerializerOptions.Web)!.CustomActions.Single();
    }

    /// <summary>Une fiche de la 25.5 n'a pas de précisions, et n'en gagne pas à l'enregistrement.</summary>
    [Fact]
    public void Fiche255_ResteAuMemeFormat()
        => JsonSerializer.Serialize(new RollAction { Contexts = ["attaque"] }, JsonSerializerOptions.Web)
            .Should().NotContain("details");

    /// <summary>Une sélection vide affiche déjà tout et reste vide.</summary>
    [Fact]
    public async Task Create_SelectionVide_ResteVide()
    {
        var repository = new RecordingRepository();
        var character = new CharacterModel();

        await new DefaultCreateCustomActionUseCase(repository).ExecuteAsync(character, "Tir", Details("defense"));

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

    private static ActionDetails Details(string typeId, params (string Characteristic, string Value)[] values)
        => new(typeId, values.ToDictionary(value => value.Characteristic, value => value.Value));

    private sealed class FakeActionRepository : ActionRepository
    {
        public ActionCatalog Catalog { get; } = new([], []);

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
