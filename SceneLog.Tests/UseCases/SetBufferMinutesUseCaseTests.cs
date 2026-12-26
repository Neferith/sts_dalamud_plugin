using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Tests.Fakes;
using Xunit;

namespace SceneLog.Tests.UseCases;

/// <summary>Tests du use case de durée du tampon.</summary>
public sealed class SetBufferMinutesUseCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly Speaker Alice = new("Alice", "MondeA");

    [Fact]
    public void Execute_AppliqueLaDureeEtLaPurgeImmediate()
    {
        var clock = new FakeTimeProvider(T0);
        var recorder = new SceneRecorder(clock, bufferMinutes: 60);
        recorder.Capture(SceneChannel.Say, null, Alice, "ancien", T0);
        clock.Advance(TimeSpan.FromMinutes(30));
        var useCase = new SetBufferMinutesUseCase(recorder);

        useCase.Execute(10);

        recorder.BufferedCount.Should().Be(0);
    }

    [Fact]
    public void Execute_AcepteLesBornesZeroEtSoixante()
    {
        var recorder = new SceneRecorder(new FakeTimeProvider(T0));
        var useCase = new SetBufferMinutesUseCase(recorder);

        useCase.Execute(0);
        useCase.Execute(60);

        recorder.BufferedCount.Should().Be(0);
    }

    [Fact]
    public void Execute_HorsBornes_LeveLaMemeExceptionQueSceneRecorder()
    {
        var recorder = new SceneRecorder(new FakeTimeProvider(T0));
        var useCase = new SetBufferMinutesUseCase(recorder);

        var negative = () => useCase.Execute(-1);
        var tooHigh = () => useCase.Execute(61);

        negative.Should().Throw<ArgumentOutOfRangeException>()
            .Which.ParamName.Should().Be("minutes");
        tooHigh.Should().Throw<ArgumentOutOfRangeException>()
            .Which.ParamName.Should().Be("minutes");
    }
}
