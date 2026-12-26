using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Extensions;

public class DurationFormatExtensionsTests
{
    [Fact]
    public void FormatMinutesAsDuration_UsesTheCompactDuration()
    {
        double? minutes = 177.3;

        minutes.FormatMinutesAsDuration().Should().Be("2h 57m");
    }

    [Fact]
    public void FormatMinutesAsDuration_WithoutSamples_IsADash()
    {
        double? minutes = null;

        minutes.FormatMinutesAsDuration().Should().Be("—");
    }

    [Theory]
    [InlineData(0, "<1s")]
    [InlineData(0.4, "<1s")]
    [InlineData(0.5, "<1s")]
    [InlineData(0.6, "1s")]
    [InlineData(65, "1m 5s")]
    public void FormatTurnGap_RoundsToTheSecond_AndReadsZeroAsUnderASecond(double seconds, string expected)
    {
        TimeSpan? gap = TimeSpan.FromSeconds(seconds);

        gap.FormatTurnGap(toTheSecond: true).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, "<1m")]
    [InlineData(30, "<1m")]
    [InlineData(60, "1m")]
    [InlineData(90, "1m")]
    [InlineData(3_690, "1h 1m")]
    public void FormatTurnGap_ToTheMinute_CutsTheSecondsOff_AndReadsAGapUnderAMinuteAsSuch(double seconds, string expected)
    {
        TimeSpan? gap = TimeSpan.FromSeconds(seconds);

        gap.FormatTurnGap(toTheSecond: false).Should().Be(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FormatTurnGap_WithoutSamples_IsADash(bool toTheSecond)
    {
        TimeSpan? gap = null;

        gap.FormatTurnGap(toTheSecond).Should().Be("—");
    }

    [Theory]
    [InlineData(0, true, "0s")]
    [InlineData(59.9, true, "59s")]
    [InlineData(291, true, "4m 51s")]
    [InlineData(0, false, "<1m")]
    [InlineData(59.9, false, "<1m")]
    [InlineData(291, false, "4m")]
    public void FormatSpan_CutsToWhatTheTimesKnow(double seconds, bool toTheSecond, string expected) =>
        TimeSpan.FromSeconds(seconds).FormatSpan(toTheSecond).Should().Be(expected);

    [Theory]
    [InlineData(0, "<1s")]
    [InlineData(0.999, "<1s")]
    [InlineData(1, "1s")]
    [InlineData(65.9, "1m 5s")]
    public void FormatElapsed_CutsToWholeSeconds_AndReadsLessThanOneAsUnderASecond(double seconds, string expected) =>
        TimeSpan.FromSeconds(seconds).FormatElapsed().Should().Be(expected);

    [Theory]
    [InlineData(0, "—")]
    [InlineData(45, "<1m")]
    [InlineData(61, "~2m")]
    [InlineData(3_550, "~1h")]
    public void FormatEstimate_RoundsUpToWholeMinutes(int seconds, string expected)
    {
        TimeSpan.FromSeconds(seconds).FormatEstimate().Should().Be(expected);
    }

    [Theory]
    [InlineData(0, "—")]
    [InlineData(30, "under a minute")]
    [InlineData(60, "1–2 min")]
    [InlineData(522, "8–10 min")]
    [InlineData(546, "5–10 min")]
    [InlineData(1_387, "20–25 min")]
    [InlineData(7_200, "1 h 50 min – 2 h 10 min")]
    public void FormatEstimateRange_RoundsTheSpreadAroundTheEstimate_AndKeepsTheEstimateInside(int seconds, string expected)
    {
        TimeSpan.FromSeconds(seconds).FormatEstimateRange().Should().Be(expected);
    }
}
