using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class CalendarNamesTests
{
    [Fact]
    public void Months_RunJanuaryToDecember()
    {
        // Act & Assert
        CalendarNames.ShortMonths.Should().Equal("Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec");
        CalendarNames.Months.Should().HaveCount(12).And.StartWith("January").And.EndWith("December");
        CalendarNames.ShortMonth(5).Should().Be("May");
        CalendarNames.Month(9).Should().Be("September");
    }

    [Fact]
    public void Days_AreIndexedByDayOfWeek()
    {
        // Act & Assert
        CalendarNames.ShortDaysSundayFirst.Should().Equal("Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat");
        CalendarNames.DaysSundayFirst[(int)DayOfWeek.Wednesday].Should().Be("Wednesday");
    }
}
