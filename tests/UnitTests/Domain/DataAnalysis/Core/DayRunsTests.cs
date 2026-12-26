using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class DayRunsTests
{
    [Fact]
    public void Of_SplitsTheDaysAtEveryGap_InTheirOrder()
    {
        // Arrange
        var days = new[] { 1, 2, 3, 5, 7, 8 }.Select(Day).ToList();

        // Act
        var runs = DayRuns.Of(days);

        // Assert
        runs.Should().Equal(new TimePeriod(Day(1), Day(3)), new TimePeriod(Day(5), Day(5)), new TimePeriod(Day(7), Day(8)));
    }

    [Fact]
    public void Of_ARunCrossesTheMonthEnd()
    {
        // Arrange
        List<DateTime> days = [new(2024, 2, 28), new(2024, 2, 29), new(2024, 3, 1)];

        // Act
        var runs = DayRuns.Of(days);

        // Assert
        runs.Should().ContainSingle().Which.PeriodDuration.Should().Be(3);
    }

    [Fact]
    public void Of_NoDays_HasNoRuns()
    {
        // Act
        var runs = DayRuns.Of([]);

        // Assert
        runs.Should().BeEmpty();
    }

    private static DateTime Day(int day) => new(2024, 1, day);
}
