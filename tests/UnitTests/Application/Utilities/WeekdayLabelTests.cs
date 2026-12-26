using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class WeekdayLabelTests
{
    [Fact]
    public void MondayFirst_StartsTheWeekOnMonday()
    {
        WeekdayLabel.MondayFirst.Select(WeekdayLabel.Short).Should().Equal("Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun");
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, 0)]
    [InlineData(DayOfWeek.Saturday, 5)]
    [InlineData(DayOfWeek.Sunday, 6)]
    public void Position_IsTheDaysPlaceInAMondayFirstWeek(DayOfWeek day, int expected)
    {
        WeekdayLabel.Position(day).Should().Be(expected);
        WeekdayLabel.MondayFirst[expected].Should().Be(day);
    }

    [Fact]
    public void HeatmapRows_PutSundayAtTheBottom()
    {
        WeekdayLabel.HeatmapRows[0].Should().Be(DayOfWeek.Sunday);
        WeekdayLabel.HeatmapRows[^1].Should().Be(DayOfWeek.Monday);
    }

    [Fact]
    public void Full_IsTheEnglishName()
    {
        WeekdayLabel.Full(DayOfWeek.Wednesday).Should().Be("Wednesday");
    }
}
