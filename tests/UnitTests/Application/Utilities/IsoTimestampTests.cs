using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class IsoTimestampTests
{
    private static readonly DateTime Time = new(2026, 10, 23, 0, 10, 30, 45);

    [Fact]
    public void Timestamps_KeepIsoSeparators_UnderACultureWithItsOwnSeparators()
    {
        // Arrange
        var regional = (CultureInfo)CultureInfo.GetCultureInfo("uk-UA").Clone();
        regional.DateTimeFormat.TimeSeparator = ".";
        regional.DateTimeFormat.DateSeparator = "/";
        using var _ = CultureScope.Use(regional);

        // Act
        var minute = IsoTimestamp.ToMinute(Time);
        var second = IsoTimestamp.ToSecond(Time);
        var millisecond = IsoTimestamp.ToMillisecond(Time);

        // Assert
        minute.Should().Be("2026-10-23 00:10");
        second.Should().Be("2026-10-23 00:10:30");
        millisecond.Should().Be("2026-10-23 00:10:30.045");
    }
}
