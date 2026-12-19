using Sts.Domain.Character;

namespace Sts.Domain.Tests.Character.Fakes;

/// <summary>
/// Implémentation contrôlée de <see cref="ICharacterRepository"/> pour tester les use cases.
/// </summary>
internal sealed class FakeCharacterRepository : ICharacterRepository
{
    public List<Sts.Domain.Character.Character> Characters { get; } = [];
    public Sts.Domain.Character.Character? SavedCharacter { get; private set; }

    public Task<IReadOnlyList<Sts.Domain.Character.Character>> GetAllAsync()
        => Task.FromResult<IReadOnlyList<Sts.Domain.Character.Character>>([.. Characters]);

    public Task<IReadOnlyList<Sts.Domain.Character.Character>> GetByUserIdAsync(Guid userId)
        => Task.FromResult<IReadOnlyList<Sts.Domain.Character.Character>>(
            [.. Characters.Where(c => c.UserId == userId)]);

    public Task<Sts.Domain.Character.Character?> GetByIdAsync(Guid id)
        => Task.FromResult(Characters.FirstOrDefault(c => c.Id == id));

    public Task SaveAsync(Sts.Domain.Character.Character character)
    {
        SavedCharacter = character;
        Characters.RemoveAll(c => c.Id == character.Id);
        Characters.Add(character);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id)
    {
        Characters.RemoveAll(c => c.Id == id);
        return Task.CompletedTask;
    }
}
