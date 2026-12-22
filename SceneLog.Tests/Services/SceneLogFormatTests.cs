using FluentAssertions;
using SceneLog.Domain.Capture;
using SceneLog.Services;
using Xunit;

namespace SceneLog.Tests.Services;

public sealed class SceneLogFormatTests
{
    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(42, "00:42")]
    [InlineData(65, "01:05")]
    [InlineData(3599, "59:59")]
    [InlineData(3600, "1:00:00")]
    [InlineData(3723, "1:02:03")]
    public void FormatElapsed_FormatsMinutesSeconds(int seconds, string expected)
    {
        SceneLogFormat.FormatElapsed(TimeSpan.FromSeconds(seconds)).Should().Be(expected);
    }

    [Fact]
    public void FormatElapsed_Negative_ClampedToZero()
    {
        SceneLogFormat.FormatElapsed(TimeSpan.FromSeconds(-5)).Should().Be("00:00");
    }

    [Fact]
    public void FormatDtrText_Recording_ShowsRecWithElapsed()
    {
        SceneLogFormat.FormatDtrText(RecorderState.Recording, TimeSpan.FromSeconds(42)).Should().Be("REC 00:42");
    }

    [Fact]
    public void FormatDtrText_Paused_ShowsPause()
    {
        SceneLogFormat.FormatDtrText(RecorderState.Paused, TimeSpan.FromSeconds(42)).Should().Be("PAUSE");
    }

    [Fact]
    public void FormatDtrText_Idle_IsEmpty()
    {
        SceneLogFormat.FormatDtrText(RecorderState.Idle, TimeSpan.Zero).Should().BeEmpty();
    }
}
