using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class DateFormatTests
{
    private static readonly DateTime Moment = new(2026, 1, 31, 14, 5, 30);

    [Fact]
    public void Formats_FollowTheRegionalFormat()
    {
        // Arrange
        using var _ = CultureScope.Use("de-DE");

        // Act & Assert
        DateFormat.Day(Moment).Should().Be("31.01.2026");
        DateFormat.Day(DateOnly.FromDateTime(Moment)).Should().Be("31.01.2026");
        DateFormat.DayAndTime(Moment).Should().Be("31.01.2026 14:05");
        DateFormat.Time(Moment).Should().Be("14:05");
    }

    [Theory]
    [InlineData("en-US", "h:mm tt", "12:20 AM", "11:40 PM")]
    [InlineData("uk-UA", "HH:mm", "00:20", "23:40")]
    [InlineData("uk-UA", "H:mm", "0:20", "23:40")]
    public void Time_FollowsTheClockOfTheRegionalFormat(string name, string pattern, string pastMidnight, string late)
    {
        // Arrange
        using var _ = CultureScope.Use(WithClock(name, pattern));

        // Act & Assert
        DateFormat.Time(new DateTime(2026, 1, 31, 0, 20, 59)).Should().Be(pastMidnight);
        DateFormat.Time(new TimeSpan(0, 20, 59)).Should().Be(pastMidnight);
        DateFormat.Time(new TimeSpan(1, 23, 40, 0)).Should().Be(late);
    }

    // The clock a culture comes with differs between Windows and Linux.
    private static CultureInfo WithClock(string name, string pattern)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
        culture.DateTimeFormat.ShortTimePattern = pattern;
        return culture;
    }

    [Fact]
    public void Day_ReadsTheCultureOnEveryCall()
    {
        // Act
        string german;
        using (CultureScope.Use("de-DE"))
            german = DateFormat.Day(Moment);
        string american;
        using (CultureScope.Use("en-US"))
            american = DateFormat.Day(Moment);

        // Assert
        german.Should().Be("31.01.2026");
        american.Should().Be("1/31/2026");
    }

    [Fact]
    public void OptionalDates_FormatAsTheirValueAndKeepAMissingOneMissing()
    {
        // Arrange
        using var _ = CultureScope.Use("de-DE");
        DateTime? missing = null;
        DateOnly? missingDay = null;

        // Act & Assert
        DateFormat.Day((DateTime?)Moment).Should().Be("31.01.2026");
        DateFormat.Day((DateOnly?)DateOnly.FromDateTime(Moment)).Should().Be("31.01.2026");
        DateFormat.DayAndTime((DateTime?)Moment).Should().Be("31.01.2026 14:05");
        DateFormat.Day(missing).Should().BeNull();
        DateFormat.Day(missingDay).Should().BeNull();
        DateFormat.DayAndTime(missing).Should().BeNull();
    }
}
