using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class ClockFormatTests
{
    [Theory]
    [InlineData(0, "00", "00:00")]
    [InlineData(7, "07", "07:00")]
    [InlineData(23, "23", "23:00")]
    public void Hours_AreTwoDigits(int hour, string ofDay, string whole)
    {
        // Act & Assert
        ClockFormat.HourOfDay(hour).Should().Be(ofDay);
        ClockFormat.Hour(hour).Should().Be(whole);
    }

    [Fact]
    public void Hours_AreTheSameInAnyRegionalFormat()
    {
        // Arrange
        using var _ = CultureScope.Use("ar-SA");

        // Act & Assert
        ClockFormat.HourOfDay(9).Should().Be("09");
    }
}
