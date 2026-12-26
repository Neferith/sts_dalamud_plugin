using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;

namespace STSPlugin.Tests.UseCase.Character;

internal sealed class FakeCharacterRepository : ICharacterRepository
{
    public int SaveCount { get; private set; }
    public Sts.Domain.Character.Character? SavedCharacter { get; private set; }
    public Exception? SaveError { get; set; }

    public Task<IReadOnlyList<Sts.Domain.Character.Character>> GetAllAsync()
        => Task.FromResult<IReadOnlyList<Sts.Domain.Character.Character>>([]);

    public Task<IReadOnlyList<Sts.Domain.Character.Character>> GetByUserIdAsync(Guid userId)
        => Task.FromResult<IReadOnlyList<Sts.Domain.Character.Character>>([]);

    public Task<Sts.Domain.Character.Character?> GetByIdAsync(Guid id)
        => Task.FromResult<Sts.Domain.Character.Character?>(null);

    public Task SaveAsync(Sts.Domain.Character.Character character)
    {
        SaveCount++;
        SavedCharacter = character;
        return SaveError is null ? Task.CompletedTask : Task.FromException(SaveError);
    }

    public Task DeleteAsync(Guid id) => Task.CompletedTask;
}

internal sealed class FakeTraitRepository(params Trait[] traits) : TraitRepository
{
    private readonly Dictionary<string, Trait> _traits = traits.ToDictionary(t => t.Id);

    public IReadOnlyList<Trait> GetAll() => [.. _traits.Values];

    public Trait? GetById(string id) => _traits.GetValueOrDefault(id);

    public IReadOnlyList<Trait> GetByCategory(TraitCategory category) => [];

    public IReadOnlyList<Trait> GetByJobId(string? jobId) => [];
}

internal sealed class FakeAbilityRepository(params Ability[] abilities) : AbilityRepository
{
    private readonly Dictionary<string, Ability> _abilities = abilities.ToDictionary(a => a.Id);

    public IReadOnlyList<Ability> GetAll() => [.. _abilities.Values];

    public Ability? GetById(string id) => _abilities.GetValueOrDefault(id);

    public IReadOnlyList<Ability> GetByCategory(AbilityCategory category) => [];

    public IReadOnlyList<Ability> GetByJobId(string? jobId) => [];

    public IReadOnlyList<Ability> GetWeapons() => [];
}
