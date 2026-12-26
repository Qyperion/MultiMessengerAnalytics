using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.StatisticTabs;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class SessionDurationFormatTests
{
    [Theory]
    [InlineData(0, "0s")]
    [InlineData(45, "45s")]
    [InlineData(60, "1m")]
    [InlineData(312, "5m 12s")]
    [InlineData(3600, "1h")]
    [InlineData(5760, "1h 36m")]
    [InlineData(21600, "6h")]
    [InlineData(172800, "2d")]
    [InlineData(187200, "2d 4h")]
    public void FormatDuration_ShowsTwoUnits_AndDropsAZeroMinorOne(int seconds, string expected)
    {
        // Act & Assert
        TestTab.Format(TimeSpan.FromSeconds(seconds)).Should().Be(expected);
    }

    private sealed class TestTab : SessionTabBase
    {
        public static string Format(TimeSpan span) => FormatDuration(span);
    }
}
