using FluentAssertions;
using Sts.Domain.User;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;
using UserModel = Sts.Domain.User.User;

namespace Sts.Domain.Tests.Auth;

public sealed class AuthenticateUserUseCaseTests
{
    private sealed class FakeUserRepository : IUserRepository
    {
        public UserModel? UserToReturn { get; set; }

        public Task<IReadOnlyList<UserModel>> GetAllAsync()
            => Task.FromResult<IReadOnlyList<UserModel>>(UserToReturn is null ? [] : [UserToReturn]);

        public Task<UserModel?> GetByIdAsync(Guid id)
            => Task.FromResult(UserToReturn?.Id == id ? UserToReturn : null);

        public Task<UserModel?> GetByUsernameAsync(string username)
            => Task.FromResult(UserToReturn?.Username == username ? UserToReturn : null);

        public Task<bool?> CreateAsync(UserModel user) => Task.FromResult<bool?>(true);
        public Task UpdatePasswordHashAsync(Guid id, string newPasswordHash) => Task.CompletedTask;
        public Task DeleteAsync(Guid id) => Task.CompletedTask;
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public int VerifyCallCount { get; private set; }
        public string? LastVerifiedHash { get; private set; }

        public string Hash(string plaintext) => $"hashed:{plaintext}";

        public bool Verify(string plaintext, string hash)
        {
            VerifyCallCount++;
            LastVerifiedHash = hash;
            return hash == $"hashed:{plaintext}";
        }
    }

    [Fact]
    public async Task ExecuteAsync_UnknownUser_ReturnsNull_ButCallsVerify()
    {
        // Arrange
        var repo = new FakeUserRepository { UserToReturn = null };
        var hasher = new FakePasswordHasher();
        var uc = new AuthenticateUserUseCase(repo, hasher);

        // Act
        var result = await uc.ExecuteAsync("unknown_user", "somepassword");

        // Assert
        result.Should().BeNull();
        hasher.VerifyCallCount.Should().Be(1, "Verify doit être appelé même si l'utilisateur est introuvable (hash factice)");
    }

    [Fact]
    public async Task ExecuteAsync_KnownUser_CorrectPassword_ReturnsUser()
    {
        // Arrange
        var user = new UserModel { Username = "john", PasswordHash = "hashed:secret" };
        var repo = new FakeUserRepository { UserToReturn = user };
        var hasher = new FakePasswordHasher();
        var uc = new AuthenticateUserUseCase(repo, hasher);

        // Act
        var result = await uc.ExecuteAsync("john", "secret");

        // Assert
        result.Should().NotBeNull();
        result!.Username.Should().Be("john");
        hasher.VerifyCallCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_KnownUser_WrongPassword_ReturnsNull()
    {
        // Arrange
        var user = new UserModel { Username = "john", PasswordHash = "hashed:secret" };
        var repo = new FakeUserRepository { UserToReturn = user };
        var hasher = new FakePasswordHasher();
        var uc = new AuthenticateUserUseCase(repo, hasher);

        // Act
        var result = await uc.ExecuteAsync("john", "wrongpassword");

        // Assert
        result.Should().BeNull();
        hasher.VerifyCallCount.Should().Be(1);
    }
}
