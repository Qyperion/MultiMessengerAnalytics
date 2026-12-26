using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Auth.Models;

public class ZonePeriodsClaimTests
{
    private static readonly TimeZoneInfo London = TestTimeZones.System(windowsId: "GMT Standard Time", ianaId: "Europe/London");
    private static readonly TimeZoneInfo Chicago = TestTimeZones.System(windowsId: "Central Standard Time", ianaId: "America/Chicago");

    private static readonly ZonePeriod YearsInLondon = new(new DateOnly(2019, 9, 1), new DateOnly(2021, 6, 30), London);
    private static readonly ZonePeriod TripToChicago = new(new DateOnly(2023, 7, 10), new DateOnly(2023, 7, 24), Chicago);

    [Fact]
    public void ValueOf_WithoutPeriods_IsNoValue()
    {
        // Act & Assert
        ZonePeriodsClaim.ValueOf([]).Should().BeNull();
    }

    [Fact]
    public void ValueOf_WritesEachPeriodsDaysAndZoneId_ByFirstDay()
    {
        // Act
        var value = ZonePeriodsClaim.ValueOf([TripToChicago, YearsInLondon]);

        // Assert
        value.Should().Be($"2019-09-01..2021-06-30={London.Id};2023-07-10..2023-07-24={Chicago.Id}");
    }

    [Fact]
    public void Parse_WhatItWrote_GivesTheSamePeriods()
    {
        // Act
        var periods = ZonePeriodsClaim.Parse(ZonePeriodsClaim.ValueOf([YearsInLondon, TripToChicago]));

        // Assert
        periods.Should().Equal(YearsInLondon, TripToChicago);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_WithoutAValue_GivesNoPeriods(string? value)
    {
        // Act & Assert
        ZonePeriodsClaim.Parse(value).Should().BeEmpty();
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("2019-09-01..2021-06-30")]
    [InlineData("2019-09-01=UTC")]
    [InlineData("2019-13-01..2021-06-30=UTC")]
    [InlineData("01.09.2019..30.06.2021=UTC")]
    [InlineData("2019-09-01..2021-06-30=Not/AZone")]
    [InlineData("2021-06-30..2019-09-01=UTC")]
    public void Parse_LeavesOutAnEntryThatDoesNotRead_AndKeepsTheRest(string entry)
    {
        // Arrange
        var written = ZonePeriodsClaim.ValueOf([TripToChicago]);

        // Act
        var periods = ZonePeriodsClaim.Parse($"{entry};{written}");

        // Assert
        periods.Should().Equal(TripToChicago);
    }

    [Fact]
    public void Parse_LeavesOutAPeriodThatSharesADayWithOneAlreadyTaken()
    {
        // Act
        var periods = ZonePeriodsClaim.Parse(
            $"2019-09-01..2021-06-30={London.Id};2021-06-30..2021-12-31={Chicago.Id};2023-07-10..2023-07-24={Chicago.Id}");

        // Assert
        periods.Should().Equal(YearsInLondon, TripToChicago);
    }
}
