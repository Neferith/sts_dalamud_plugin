using FluentAssertions;
using Sts.Domain.Character;
using Sts.Domain.User;
using Xunit;

namespace Sts.Domain.Tests.Character;

public sealed class CharacterLimitsTests
{
    [Fact]
    public void MaxFor_Member_Returns1()
    {
        CharacterLimits.MaxFor(UserRole.Member).Should().Be(1);
    }

    [Fact]
    public void MaxFor_Admin_Returns8()
    {
        CharacterLimits.MaxFor(UserRole.Admin).Should().Be(8);
    }

    [Fact]
    public void MaxFor_UnknownRole_ReturnsStrictest()
    {
        CharacterLimits.MaxFor((UserRole)999).Should().Be(1);
    }
}
