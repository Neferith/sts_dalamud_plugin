using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.Tests.Character.Fakes;
using Sts.Domain.User;
using Xunit;

namespace Sts.Domain.Tests.Character.UseCases;

public sealed class CreateCharacterUseCaseTests
{
    private static Sts.Domain.Character.Character MakeCharacter(Guid userId, string name = "Existing")
        => new() { Id = Guid.NewGuid(), Name = name, UserId = userId };

    [Fact]
    public async Task ExecuteAsync_MemberWith0Character_CreatesSuccessfully()
    {
        var repo = new FakeCharacterRepository();
        var uc = new CreateCharacterUseCase(repo);
        var userId = Guid.NewGuid();

        var result = await uc.ExecuteAsync("NewChar", RankKey.Novice, userId, UserRole.Member);

        result.Error.Should().BeNull();
        result.Character.Should().NotBeNull();
        result.Character!.Name.Should().Be("NewChar");
        result.Character.UserId.Should().Be(userId);
        repo.SavedCharacter.Should().NotBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_MemberWith1Character_ReturnsLimitReached()
    {
        var repo = new FakeCharacterRepository();
        var userId = Guid.NewGuid();
        repo.Characters.Add(MakeCharacter(userId));
        var uc = new CreateCharacterUseCase(repo);

        var result = await uc.ExecuteAsync("NewChar", RankKey.Novice, userId, UserRole.Member);

        result.Error.Should().Be(CreateCharacterError.LimitReached);
        result.Character.Should().BeNull();
        repo.SavedCharacter.Should().BeNull();
    }

    [Fact]
    public async Task ExecuteAsync_AdminWith7Characters_CreatesSuccessfully()
    {
        var repo = new FakeCharacterRepository();
        var userId = Guid.NewGuid();
        for (var i = 0; i < 7; i++)
            repo.Characters.Add(MakeCharacter(userId, $"Char{i}"));
        var uc = new CreateCharacterUseCase(repo);

        var result = await uc.ExecuteAsync("NewChar", RankKey.Novice, userId, UserRole.Admin);

        result.Error.Should().BeNull();
        result.Character.Should().NotBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_AdminWith8Characters_ReturnsLimitReached()
    {
        var repo = new FakeCharacterRepository();
        var userId = Guid.NewGuid();
        for (var i = 0; i < 8; i++)
            repo.Characters.Add(MakeCharacter(userId, $"Char{i}"));
        var uc = new CreateCharacterUseCase(repo);

        var result = await uc.ExecuteAsync("NewChar", RankKey.Novice, userId, UserRole.Admin);

        result.Error.Should().Be(CreateCharacterError.LimitReached);
        result.Character.Should().BeNull();
        repo.SavedCharacter.Should().BeNull();
    }

    [Fact]
    public async Task ExecuteAsync_NullUserId_NoLimitApplies()
    {
        var repo = new FakeCharacterRepository();
        // even with many characters in repo (from other users or local)
        for (var i = 0; i < 10; i++)
            repo.Characters.Add(new Sts.Domain.Character.Character { Id = Guid.NewGuid(), Name = $"Char{i}", UserId = null });
        var uc = new CreateCharacterUseCase(repo);

        var result = await uc.ExecuteAsync("NewChar", RankKey.Novice, null, UserRole.Member);

        result.Error.Should().BeNull();
        result.Character.Should().NotBeNull();
        result.Character!.UserId.Should().BeNull();
    }
}
