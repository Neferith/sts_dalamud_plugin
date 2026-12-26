using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using Xunit;

namespace SceneLog.Tests.UseCases;

/// <summary>Tests de la hiérarchie des exceptions portant un identifiant de scène.</summary>
public sealed class SceneExceptionTests
{
    [Fact]
    public void SceneRefusedException_PartageLaBaseEtResteUneInvalidOperationException()
    {
        var sceneId = Guid.NewGuid();
        var exception = new SceneRefusedException(sceneId, "Refus.");

        exception.Should().BeAssignableTo<SceneException>().Which.SceneId.Should().Be(sceneId);
        exception.Should().BeAssignableTo<InvalidOperationException>();
        exception.Message.Should().Be("Refus.");
        exception.Message.Should().NotContain(sceneId.ToString());
    }

    [Fact]
    public void GetSceneId_LitLesDataSansChangerInvalidDataException()
    {
        var sceneId = Guid.NewGuid();
        var exception = SceneException.WithSceneId(
            new InvalidDataException("Lecture impossible."), sceneId);

        exception.Should().BeOfType<InvalidDataException>();
        SceneException.GetSceneId(exception).Should().Be(sceneId);
        exception.Message.Should().NotContain(sceneId.ToString());
    }
}
