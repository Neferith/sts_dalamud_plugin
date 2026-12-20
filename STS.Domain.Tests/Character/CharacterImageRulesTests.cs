using FluentAssertions;
using Sts.Domain.Character;
using Xunit;

namespace Sts.Domain.Tests.Character;

public sealed class CharacterImageRulesTests
{
    [Theory]
    [InlineData(".jpg", true)]
    [InlineData(".jpeg", true)]
    [InlineData(".png", true)]
    [InlineData(".webp", true)]
    [InlineData(".JPG", true)]
    [InlineData(".PNG", true)]
    [InlineData(".gif", false)]
    [InlineData(".bmp", false)]
    [InlineData(".txt", false)]
    [InlineData("", false)]
    public void IsExtensionAllowed_ReturnsExpected(string extension, bool expected)
    {
        CharacterImageRules.IsExtensionAllowed(extension).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1024, true)]
    [InlineData(5 * 1024 * 1024, true)]
    [InlineData(5 * 1024 * 1024 + 1, false)]
    [InlineData(10 * 1024 * 1024, false)]
    public void IsSizeAllowed_ReturnsExpected(long sizeBytes, bool expected)
    {
        CharacterImageRules.IsSizeAllowed(sizeBytes).Should().Be(expected);
    }

    [Fact]
    public void MaxFileSizeBytes_Is5MB()
    {
        CharacterImageRules.MaxFileSizeBytes.Should().Be(5 * 1024 * 1024);
    }
}
