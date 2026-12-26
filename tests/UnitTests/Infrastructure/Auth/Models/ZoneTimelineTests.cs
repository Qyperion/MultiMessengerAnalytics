using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Auth.Models;

public class ZoneTimelineTests
{
    private static readonly TimeZoneInfo Kyiv = TestTimeZones.Kyiv;
    private static readonly TimeZoneInfo London = TestTimeZones.System(windowsId: "GMT Standard Time", ianaId: "Europe/London");
    private static readonly TimeZoneInfo Chicago = TestTimeZones.System(windowsId: "Central Standard Time", ianaId: "America/Chicago");

    [Fact]
    public void WithoutPeriods_EveryMomentIsInTheDefaultZone_AndTheKeyIsItsId()
    {
        // Arrange
        var timeline = new ZoneTimeline(Kyiv);

        // Act & Assert
        timeline.ZoneAt(DateTime.MinValue).Should().BeSameAs(Kyiv);
        timeline.ZoneAt(Utc("2026-07-01T12:00:00")).Should().BeSameAs(Kyiv);
        timeline.ZoneAt(DateTime.MaxValue).Should().BeSameAs(Kyiv);
        timeline.Periods.Should().BeEmpty();
        timeline.Key.Should().Be(Kyiv.Id);
    }

    [Theory]
    [InlineData("2026-01-10T05:59:59", false)]
    [InlineData("2026-01-10T06:00:00", true)]
    [InlineData("2026-01-11T18:00:00", true)]
    [InlineData("2026-01-13T05:59:59", true)]
    [InlineData("2026-01-13T06:00:00", false)]
    public void APeriod_RunsFromTheStartOfItsFirstDayToTheEndOfItsLast_OnItsOwnCalendar(string utc, bool inThePeriod)
    {
        // Arrange — Chicago is six hours behind UTC in January, so its 10 January starts at 06:00 UTC.
        var timeline = new ZoneTimeline(Kyiv, [Period("2026-01-10", "2026-01-12", Chicago)]);

        // Act & Assert
        timeline.ZoneAt(Utc(utc)).Should().BeSameAs(inThePeriod ? Chicago : Kyiv);
    }

    [Fact]
    public void APeriodOfOneDay_CoversThatDay()
    {
        // Arrange
        var timeline = new ZoneTimeline(Kyiv, [Period("2026-01-10", "2026-01-10", London)]);

        // Act & Assert
        timeline.ZoneAt(Utc("2026-01-09T23:59:59")).Should().BeSameAs(Kyiv);
        timeline.ZoneAt(Utc("2026-01-10T00:00:00")).Should().BeSameAs(London);
        timeline.ZoneAt(Utc("2026-01-10T23:59:59")).Should().BeSameAs(London);
        timeline.ZoneAt(Utc("2026-01-11T00:00:00")).Should().BeSameAs(Kyiv);
    }

    [Fact]
    public void APeriodFollowedOnTheNextDayByOneFurtherWest_LastsUntilThatOneStarts()
    {
        // Kyiv's 10 January ends at 22:00 UTC and London's 11 January starts at 00:00 UTC: the two hours between must
        // not fall to the default zone.

        // Arrange
        var timeline = new ZoneTimeline(Chicago, [Period("2026-01-01", "2026-01-10", Kyiv), Period("2026-01-11", "2026-01-20", London)]);

        // Act & Assert
        timeline.ZoneAt(Utc("2026-01-10T23:00:00")).Should().BeSameAs(Kyiv);
        timeline.ZoneAt(Utc("2026-01-11T00:00:00")).Should().BeSameAs(London);
    }

    [Fact]
    public void APeriodFollowedOnTheNextDayByOneFurtherEast_EndsWhenThatOneStarts()
    {
        // London's 10 January ends at 00:00 UTC, two hours after Kyiv's 11 January started: those hours are Kyiv's.

        // Arrange
        var timeline = new ZoneTimeline(Chicago, [Period("2026-01-01", "2026-01-10", London), Period("2026-01-11", "2026-01-20", Kyiv)]);

        // Act & Assert
        timeline.ZoneAt(Utc("2026-01-10T21:59:59")).Should().BeSameAs(London);
        timeline.ZoneAt(Utc("2026-01-10T22:00:00")).Should().BeSameAs(Kyiv);
        timeline.ZoneAt(Utc("2026-01-10T23:30:00")).Should().BeSameAs(Kyiv);
    }

    [Fact]
    public void ADayBetweenTwoPeriods_IsInTheDefaultZone()
    {
        // Arrange
        var timeline = new ZoneTimeline(Kyiv, [Period("2026-01-01", "2026-01-10", London), Period("2026-01-12", "2026-01-20", London)]);

        // Act & Assert
        timeline.ZoneAt(Utc("2026-01-10T12:00:00")).Should().BeSameAs(London);
        timeline.ZoneAt(Utc("2026-01-11T12:00:00")).Should().BeSameAs(Kyiv);
        timeline.ZoneAt(Utc("2026-01-12T12:00:00")).Should().BeSameAs(London);
    }

    [Fact]
    public void Periods_AreKeptByTheirFirstDay_HoweverTheyWereGiven()
    {
        // Arrange
        var later = Period("2026-05-01", "2026-05-31", London);
        var earlier = Period("2026-01-01", "2026-01-31", Chicago);

        // Act
        var timeline = new ZoneTimeline(Kyiv, [later, earlier]);

        // Assert
        timeline.Periods.Should().Equal(earlier, later);
        timeline.ZoneAt(Utc("2026-01-15T12:00:00")).Should().BeSameAs(Chicago);
        timeline.ZoneAt(Utc("2026-05-15T12:00:00")).Should().BeSameAs(London);
    }

    [Fact]
    public void APeriodThatEndsBeforeItStarts_IsRefused()
    {
        // Act
        var build = () => new ZoneTimeline(Kyiv, [Period("2026-01-10", "2026-01-09", London)]);

        // Assert
        build.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("2026-01-10", "2026-01-20")]
    [InlineData("2026-01-05", "2026-01-10")]
    [InlineData("2026-01-12", "2026-01-13")]
    [InlineData("2026-01-01", "2026-01-31")]
    public void PeriodsThatShareADay_AreRefused(string firstDay, string lastDay)
    {
        // Act
        var build = () => new ZoneTimeline(Kyiv, [Period("2026-01-10", "2026-01-15", London), Period(firstDay, lastDay, Chicago)]);

        // Assert
        build.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Key_NamesTheDefaultZoneAndEveryPeriod_HoweverTheyWereGiven()
    {
        // Arrange
        var first = Period("2019-09-01", "2021-06-30", London);
        var second = Period("2023-07-10", "2023-07-24", Chicago);

        // Act & Assert
        new ZoneTimeline(Kyiv, [first, second]).Key.Should()
            .Be($"{Kyiv.Id};2019-09-01..2021-06-30={London.Id};2023-07-10..2023-07-24={Chicago.Id}")
            .And.Be(new ZoneTimeline(Kyiv, [second, first]).Key);
    }

    [Fact]
    public void Key_ChangesWithTheDefaultZone_AndWithAPeriodsDaysOrZone()
    {
        // Arrange
        var key = new ZoneTimeline(Kyiv, [Period("2026-01-10", "2026-01-15", London)]).Key;

        // Act & Assert
        new ZoneTimeline(Chicago, [Period("2026-01-10", "2026-01-15", London)]).Key.Should().NotBe(key);
        new ZoneTimeline(Kyiv, [Period("2026-01-10", "2026-01-16", London)]).Key.Should().NotBe(key);
        new ZoneTimeline(Kyiv, [Period("2026-01-09", "2026-01-15", London)]).Key.Should().NotBe(key);
        new ZoneTimeline(Kyiv, [Period("2026-01-10", "2026-01-15", Chicago)]).Key.Should().NotBe(key);
        new ZoneTimeline(Kyiv).Key.Should().NotBe(key);
    }

    [Fact]
    public void FromClaims_ReadsTheDefaultZoneAndThePeriods()
    {
        // Act
        var timeline = ZoneTimeline.FromClaims(Kyiv.Id, $"2026-01-10..2026-01-12={London.Id}");

        // Assert
        timeline!.Default.Id.Should().Be(Kyiv.Id);
        timeline.Periods.Should().Equal(Period("2026-01-10", "2026-01-12", London));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FromClaims_WithoutADefaultZone_GivesNoTimeline(string? defaultZone)
    {
        // Act & Assert
        ZoneTimeline.FromClaims(defaultZone, $"2026-01-10..2026-01-12={London.Id}").Should().BeNull();
    }

    private static ZonePeriod Period(string firstDay, string lastDay, TimeZoneInfo zone) =>
        new(DateOnly.Parse(firstDay, CultureInfo.InvariantCulture), DateOnly.Parse(lastDay, CultureInfo.InvariantCulture), zone);

    private static DateTime Utc(string moment) =>
        DateTime.SpecifyKind(DateTime.Parse(moment, CultureInfo.InvariantCulture), DateTimeKind.Utc);
}
