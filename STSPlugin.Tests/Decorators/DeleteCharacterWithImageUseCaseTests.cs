using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.Character.DataSources;
using STSPlugin.Decorators;
using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace STSPlugin.Tests.Decorators;

public sealed class DeleteCharacterWithImageUseCaseTests
{
    /// <summary>Fake use case de suppression — trace les appels.</summary>
    private sealed class FakeDeleteCharacterUseCase : IDeleteCharacterUseCase
    {
        public Guid? DeletedId { get; private set; }
        public Task ExecuteAsync(Guid id)
        {
            DeletedId = id;
            return Task.CompletedTask;
        }
    }

    /// <summary>Fake stockage — trace les appels, peut simuler une erreur.</summary>
    private sealed class FakeImageStorage : ICharacterImageStorage
    {
        public Guid? DeletedId { get; private set; }
        public bool ThrowOnDelete { get; set; }

        public Task SaveAsync(Guid characterId, Stream stream, string extension)
            => Task.CompletedTask;

        public Task<CharacterImage?> OpenReadAsync(Guid characterId)
            => Task.FromResult<CharacterImage?>(null);

        public Task DeleteAsync(Guid characterId)
        {
            if (ThrowOnDelete)
                throw new IOException("Fichier verrouillé");
            DeletedId = characterId;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task ExecuteAsync_DeletesCharacterThenImage()
    {
        // Arrange
        var inner = new FakeDeleteCharacterUseCase();
        var storage = new FakeImageStorage();
        var uc = new DeleteCharacterWithImageUseCase(inner, storage);
        var id = Guid.NewGuid();

        // Act
        await uc.ExecuteAsync(id);

        // Assert
        inner.DeletedId.Should().Be(id);
        storage.DeletedId.Should().Be(id);
    }

    [Fact]
    public async Task ExecuteAsync_StorageError_DoesNotFailDeletion()
    {
        // Arrange
        var inner = new FakeDeleteCharacterUseCase();
        var storage = new FakeImageStorage { ThrowOnDelete = true };
        (Guid Id, Exception Ex)? capturedError = null;
        var uc = new DeleteCharacterWithImageUseCase(inner, storage, (id, ex) => capturedError = (id, ex));
        var id = Guid.NewGuid();

        // Act — ne doit pas lever d'exception
        var act = () => uc.ExecuteAsync(id);

        // Assert
        await act.Should().NotThrowAsync();
        inner.DeletedId.Should().Be(id, "la fiche doit être supprimée malgré l'erreur stockage");
        capturedError.Should().NotBeNull();
        capturedError!.Value.Id.Should().Be(id);
        capturedError.Value.Ex.Message.Should().Be("Fichier verrouillé");
    }
}
