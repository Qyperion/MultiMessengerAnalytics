using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class HourRangeTests
{
    [Theory]
    [InlineData(11, "11:00 – 12:00")]
    [InlineData(0, "00:00 – 01:00")]
    [InlineData(23, "23:00 – 00:00")]
    public void Of_IsTheHourToTheNext_WrappingPastMidnight(int hour, string expected) =>
        HourRange.Of(hour).Should().Be(expected);

    [Fact]
    public void Between_WrapsBothEnds_ForARangeAcrossMidnight() =>
        HourRange.Between(23, 25).Should().Be("23:00 – 01:00");
}
