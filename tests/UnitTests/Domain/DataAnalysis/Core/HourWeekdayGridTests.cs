using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class HourWeekdayGridTests
{
    [Theory]
    [InlineData(DayOfWeek.Sunday, 0, 0)]
    [InlineData(DayOfWeek.Sunday, 23, 23)]
    [InlineData(DayOfWeek.Monday, 0, 24)]
    [InlineData(DayOfWeek.Wednesday, 15, 87)]
    [InlineData(DayOfWeek.Saturday, 23, 167)]
    public void IndexOf_KeepsThePersistedWeekdayMajorLayout(DayOfWeek weekday, int hour, int expected)
    {
        // Act
        int index = HourWeekdayGrid.IndexOf(weekday, hour);

        // Assert
        index.Should().Be(expected);
    }

    [Fact]
    public void Cells_CoverEveryWeekdayHourOnce()
    {
        // Act
        var indexes = Enum.GetValues<DayOfWeek>()
            .SelectMany(weekday => Enumerable.Range(0, HourWeekdayGrid.HourBins).Select(hour => HourWeekdayGrid.IndexOf(weekday, hour)))
            .ToList();

        // Assert
        HourWeekdayGrid.Cells.Should().Be(168);
        indexes.Should().OnlyHaveUniqueItems().And.HaveCount(HourWeekdayGrid.Cells).And.OnlyContain(index => index >= 0 && index < HourWeekdayGrid.Cells);
    }
}
