using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.User;
using Xunit;

namespace Sts.Domain.Tests.Character;

public sealed class CharacterAccessTests
{
    private static Sts.Domain.Character.Character MakeCharacter(Guid? userId)
        => new() { Id = Guid.NewGuid(), Name = "Test", UserId = userId };

    [Fact]
    public void CanModify_Admin_CanModifyAnyCharacter()
    {
        var character = MakeCharacter(Guid.NewGuid());
        CharacterAccess.CanModify(character, Guid.NewGuid(), UserRole.Admin).Should().BeTrue();
    }

    [Fact]
    public void CanModify_Member_OwnCharacter_ReturnsTrue()
    {
        var userId = Guid.NewGuid();
        var character = MakeCharacter(userId);
        CharacterAccess.CanModify(character, userId, UserRole.Member).Should().BeTrue();
    }

    [Fact]
    public void CanModify_Member_OtherCharacter_ReturnsFalse()
    {
        var character = MakeCharacter(Guid.NewGuid());
        CharacterAccess.CanModify(character, Guid.NewGuid(), UserRole.Member).Should().BeFalse();
    }

    [Fact]
    public void CanModify_NullUserId_AlwaysReturnsFalse()
    {
        var character = MakeCharacter(null);
        CharacterAccess.CanModify(character, null, UserRole.Member).Should().BeFalse();
    }

    [Fact]
    public void CanModify_NullUserId_Admin_StillReturnsTrue()
    {
        var character = MakeCharacter(null);
        CharacterAccess.CanModify(character, null, UserRole.Admin).Should().BeTrue();
    }

    [Fact]
    public void CanModify_Member_FacingLocalCharacter_ReturnsFalse()
    {
        // Fiche locale du plugin (UserId null), membre connecté (userId renseigné) → refusé
        var character = MakeCharacter(null);
        CharacterAccess.CanModify(character, Guid.NewGuid(), UserRole.Member).Should().BeFalse();
    }
}
