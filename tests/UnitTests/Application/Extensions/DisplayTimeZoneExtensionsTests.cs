using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;
using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Extensions;

public class DisplayTimeZoneExtensionsTests
{
    [Theory]
    [InlineData(0, 30, 2, 30)]
    [InlineData(1, 30, 4, 30)]
    public void ToDisplayTime_FollowsTheUsersZoneAcrossTheSpringForwardHour(int utcHour, int utcMinute, int localHour, int localMinute)
    {
        // Arrange — Kyiv moves from UTC+2 to UTC+3 at 01:00 UTC on 29 March 2026.
        var appState = AppStateIn(TestTimeZones.Kyiv);
        var utc = new DateTime(2026, 3, 29, utcHour, utcMinute, 0, DateTimeKind.Utc);

        // Act
        var shown = appState.ToDisplayTime(utc);

        // Assert
        shown.Should().Be(new DateTime(2026, 3, 29, localHour, localMinute, 0));
        shown.Kind.Should().Be(DateTimeKind.Unspecified);
    }

    [Fact]
    public void ToDisplayTime_ReadsAnUnspecifiedInstantAsUtc()
    {
        // Arrange
        var appState = AppStateIn(TestTimeZones.Kyiv);

        // Act & Assert
        appState.ToDisplayTime(new DateTime(2026, 7, 1, 12, 0, 0)).Should().Be(new DateTime(2026, 7, 1, 15, 0, 0));
    }

    [Fact]
    public void ToDisplayTime_WithoutAZone_KeepsUtc()
    {
        // Arrange
        var utc = new DateTime(2026, 7, 1, 23, 30, 0, DateTimeKind.Utc);
        var signedOut = new ScopedAppState();

        // Act & Assert
        signedOut.DefaultTimeZone.Should().Be(TimeZoneInfo.Utc);
        signedOut.ToDisplayTime(utc).Should().Be(new DateTime(2026, 7, 1, 23, 30, 0));
        ((ScopedAppState?)null).ToDisplayTime(utc).Should().Be(new DateTime(2026, 7, 1, 23, 30, 0));
    }

    [Fact]
    public void ToDisplayTime_OfAnOptionalInstant_ProjectsItAndKeepsAMissingOneMissing()
    {
        // Arrange
        var appState = AppStateIn(TestTimeZones.Kyiv);
        DateTime? missing = null;

        // Act & Assert
        appState.ToDisplayTime((DateTime?)new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc))
            .Should().Be(new DateTime(2026, 7, 1, 15, 0, 0));
        appState.ToDisplayTime(missing).Should().BeNull();
    }

    [Fact]
    public void ListDay_IsTheDayInTheUsersZone()
    {
        // Arrange — 22:30 UTC is already the next day in Kyiv.
        using var _ = CultureScope.Use("de-DE");
        var appState = AppStateIn(TestTimeZones.Kyiv);
        var lateEveningUtc = new DateTime(2026, 7, 1, 22, 30, 0, DateTimeKind.Utc);
        DateTime? missing = null;

        // Act & Assert
        appState.ListDay(lateEveningUtc).Should().Be("02.07.2026");
        appState.ListDay(missing).Should().BeNull();
    }

    [Fact]
    public void ToZone_ThroughATimelineWithoutPeriods_IsTheZonesOwnProjection_HourByHourOverAYear()
    {
        // Arrange
        var zone = TestTimeZones.Kyiv;
        var timeline = new ZoneTimeline(zone);
        var start = new DateTime(2026, 1, 1, 0, 30, 0, DateTimeKind.Utc);
        var hours = Enumerable.Range(0, 366 * 24).Select(hour => start.AddHours(hour)).ToList();

        // Act
        var throughTheTimeline = hours.Select(utc => utc.ToZone(timeline)).ToList();

        // Assert
        throughTheTimeline.Should().Equal(hours.Select(utc => utc.ToZone(zone)));
        throughTheTimeline.Should().OnlyContain(shown => shown.Kind == DateTimeKind.Unspecified);
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    public void ToZone_ThroughATimeline_ReadsAnInstantWithoutAKindAsUtc(DateTimeKind kind)
    {
        // Arrange
        var timeline = new ZoneTimeline(TimeZoneInfo.Utc, [new ZonePeriod(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 1), TestTimeZones.Kyiv)]);

        // Act & Assert
        new DateTime(2026, 7, 1, 12, 0, 0, kind).ToZone(timeline).Should().Be(new DateTime(2026, 7, 1, 15, 0, 0));
    }

    [Theory]
    [InlineData("2026-01-09T12:00:00", "2026-01-09T14:00:00")]
    [InlineData("2026-01-10T12:00:00", "2026-01-10T06:00:00")]
    [InlineData("2026-01-12T12:00:00", "2026-01-12T06:00:00")]
    [InlineData("2026-01-13T12:00:00", "2026-01-13T14:00:00")]
    public void ToDisplayTime_OnADayOfAPeriod_IsInThePeriodsZone_AndInTheDefaultZoneOnEveryOtherDay(string utc, string shown)
    {
        // Arrange — Kyiv is two hours ahead of UTC in January, Chicago six behind.
        var chicago = TestTimeZones.System(windowsId: "Central Standard Time", ianaId: "America/Chicago");
        var appState = AppStateIn(TestTimeZones.Kyiv, $"2026-01-10..2026-01-12={chicago.Id}");

        // Act & Assert
        appState.ToDisplayTime(Moment(utc, DateTimeKind.Utc)).Should().Be(Moment(shown, DateTimeKind.Unspecified));
    }

    [Theory]
    [InlineData(0, 30, 2, 30)]
    [InlineData(1, 30, 4, 30)]
    public void ToDisplayTime_FollowsSummerTimeInsideAPeriod(int utcHour, int utcMinute, int localHour, int localMinute)
    {
        // Arrange — Kyiv moves from UTC+2 to UTC+3 at 01:00 UTC on 29 March 2026.
        var appState = AppStateIn(TimeZoneInfo.Utc, $"2026-03-01..2026-04-30={TestTimeZones.Kyiv.Id}");

        // Act & Assert
        appState.ToDisplayTime(new DateTime(2026, 3, 29, utcHour, utcMinute, 0, DateTimeKind.Utc))
            .Should().Be(new DateTime(2026, 3, 29, localHour, localMinute, 0));
    }

    [Fact]
    public void ListDay_OnADayOfAPeriod_IsTheDayInThePeriodsZone()
    {
        // Arrange — 22:30 UTC is the next day in Kyiv and still the same one in London.
        using var _ = CultureScope.Use("de-DE");
        var london = TestTimeZones.System(windowsId: "GMT Standard Time", ianaId: "Europe/London");
        var appState = AppStateIn(TestTimeZones.Kyiv, $"2026-01-01..2026-01-31={london.Id}");

        // Act & Assert
        appState.ListDay(new DateTime(2026, 1, 15, 22, 30, 0, DateTimeKind.Utc)).Should().Be("15.01.2026");
        appState.ListDay(new DateTime(2026, 2, 15, 22, 30, 0, DateTimeKind.Utc)).Should().Be("16.02.2026");
    }

    [Fact]
    public void ZoneTimeline_WithoutAZone_IsUtcAlone()
    {
        // Act & Assert
        new ScopedAppState().ZoneTimeline.Should().BeSameAs(ZoneTimeline.Utc);
        ((ScopedAppState?)null).ZoneTimeline.Should().BeSameAs(ZoneTimeline.Utc);
    }

    private static DateTime Moment(string text, DateTimeKind kind) =>
        DateTime.SpecifyKind(DateTime.Parse(text, CultureInfo.InvariantCulture), kind);

    private static ScopedAppState AppStateIn(TimeZoneInfo timeZone, string? zonePeriods = null)
    {
        List<Claim> claims = [new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(timeZone))];
        if (zonePeriods is not null)
            claims.Add(new Claim(CustomClaimTypes.ZonePeriods, zonePeriods));

        return new ScopedAppState { UserPrincipal = new UserPrincipal(new ClaimsIdentity(claims, JwtAuthenticationOptions.AuthenticationScheme)) };
    }
}
