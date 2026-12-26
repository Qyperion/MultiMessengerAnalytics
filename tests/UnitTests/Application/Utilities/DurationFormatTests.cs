using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class DurationFormatTests
{
    [Theory]
    [InlineData(0L, "0s")]
    [InlineData(45L, "45s")]
    [InlineData(59L, "59s")]
    [InlineData(60L, "1m")]
    [InlineData(230L, "3m 50s")]
    [InlineData(3_599L, "59m 59s")]
    [InlineData(3_600L, "1h")]
    [InlineData(3_630L, "1h")]
    [InlineData(10_620L, "2h 57m")]
    [InlineData(10_679L, "2h 57m")]
    [InlineData(86_399L, "23h 59m")]
    [InlineData(86_400L, "1d")]
    [InlineData(88_200L, "1d")]
    [InlineData(93_600L, "1d 2h")]
    [InlineData(1_601_429L, "18d 12h")]
    public void FromSeconds_ShowsTheTwoLargestUnits_CuttingOffTheRest(long seconds, string expected)
    {
        DurationFormat.FromSeconds(seconds).Should().Be(expected);
    }

    [Fact]
    public void FromSeconds_GroupsTheThousandsOfDays()
    {
        DurationFormat.FromSeconds(1_868L * 86_400 + 3_600).Should().Be(NumberFormat.Integer(1_868L) + "d 1h");
    }

    [Theory]
    [InlineData(59.4, "59s")]
    [InlineData(59.6, "1m")]
    [InlineData(3_599.6, "1h")]
    public void FromSeconds_WithDoubleSeconds_RoundsToTheSecondFirst(double seconds, string expected)
    {
        DurationFormat.FromSeconds(seconds).Should().Be(expected);
    }

    [Theory]
    [InlineData(0.5, "30s")]
    [InlineData(5.2, "5m 12s")]
    [InlineData(177.3, "2h 57m")]
    [InlineData(1_440.0 + 30, "1d")]
    [InlineData(77_940.0, "54d 3h")]
    public void FromMinutes_FormatsLikeSeconds(double minutes, string expected)
    {
        DurationFormat.FromMinutes(minutes).Should().Be(expected);
    }

    [Theory]
    [InlineData(-45L, "−45s")]
    [InlineData(-10_620L, "−2h 57m")]
    public void FromSeconds_Negative_TakesTheTypographicMinus(long seconds, string expected)
    {
        DurationFormat.FromSeconds(seconds).Should().Be(expected);
    }
}
