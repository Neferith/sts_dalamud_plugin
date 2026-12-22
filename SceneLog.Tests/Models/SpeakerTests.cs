using FluentAssertions;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Models;

public sealed class SpeakerTests
{
    // ---------------------------------------------------------------- Matches

    [Fact]
    public void Matches_SameNameAndWorld_IsTrue()
    {
        var a = new Speaker("Alice", "MondeA");

        a.Matches(new Speaker("Alice", "MondeA")).Should().BeTrue();
    }

    [Fact]
    public void Matches_SameName_OneWorldUnknown_IsTrue()
    {
        var withWorld = new Speaker("Alice", "MondeA");
        var withoutWorld = new Speaker("Alice", null);

        withWorld.Matches(withoutWorld).Should().BeTrue();
        withoutWorld.Matches(withWorld).Should().BeTrue();
    }

    [Fact]
    public void Matches_SameName_DifferentWorlds_IsFalse()
    {
        var a = new Speaker("Alice", "MondeA");

        a.Matches(new Speaker("Alice", "MondeB")).Should().BeFalse();
    }

    [Fact]
    public void Matches_DifferentNames_IsFalse()
    {
        var a = new Speaker("Alice", "MondeA");

        a.Matches(new Speaker("Bob", "MondeA")).Should().BeFalse();
        a.Matches(new Speaker("Bob", null)).Should().BeFalse();
    }

    [Fact]
    public void Matches_Null_IsFalse()
    {
        var a = new Speaker("Alice", "MondeA");

        a.Matches(null).Should().BeFalse();
    }

    [Fact]
    public void Matches_DoesNotChangeKeyNorRecordEquality()
    {
        var a = new Speaker("Alice", "MondeA");
        var b = new Speaker("Alice", "MondeA");

        a.Should().Be(b); // l'égalité du record est inchangée
        a.Key.Should().Be("Alice@MondeA");
        a.Matches(b).Should().BeTrue();
        a.Key.Should().Be("Alice@MondeA");
    }
}
