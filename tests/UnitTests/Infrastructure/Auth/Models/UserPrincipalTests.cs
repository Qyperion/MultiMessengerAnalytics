using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Auth.Models;

public class UserPrincipalTests
{
    [Fact]
    public void FromClaims_IsAuthenticatedUnderTheJwtScheme()
    {
        // Act
        var principal = UserPrincipal.FromClaims([new Claim(ClaimTypes.Sid, "session-1")]);

        // Assert
        principal.Identity!.IsAuthenticated.Should().BeTrue();
        principal.Identity.AuthenticationType.Should().Be(JwtAuthenticationOptions.AuthenticationScheme);
        principal.SessionId.Should().Be("session-1");
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("uk-UA")]
    [InlineData("en-US")]
    public void RegionalFormatCulture_ReturnsCulture_ForValidClaim(string cultureName)
    {
        // Arrange & Act
        var principal = Build(new Claim(CustomClaimTypes.RegionalFormat, cultureName));

        // Assert
        principal.RegionalFormatCulture.Should().NotBeNull();
        principal.RegionalFormatCulture!.Name.Should().Be(cultureName);
    }

    [Fact]
    public void RegionalFormatCulture_ReturnsNull_WhenClaimAbsent()
    {
        // Act & Assert
        Build().RegionalFormatCulture.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid culture!")]
    public void RegionalFormatCulture_ReturnsNull_ForEmptyOrMalformedClaim(string cultureName)
    {
        // Arrange & Act
        var principal = Build(new Claim(CustomClaimTypes.RegionalFormat, cultureName));

        // Assert
        principal.RegionalFormatCulture.Should().BeNull();
    }

    [Fact]
    public void Timezone_IsResolvedOnceForThePrincipal()
    {
        // Arrange
        var principal = Build(new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TestTimeZones.Kyiv)));

        // Act
        var first = principal.Timezone;

        // Assert
        first!.Id.Should().Be(TestTimeZones.Kyiv.Id);
        principal.Timezone.Should().BeSameAs(first);
    }

    [Fact]
    public void ZoneTimeline_IsTheDefaultZoneWithThePeriodsOfTheirClaim()
    {
        // Arrange
        var london = TestTimeZones.System(windowsId: "GMT Standard Time", ianaId: "Europe/London");
        var principal = Build(
            new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TestTimeZones.Kyiv)),
            new Claim(CustomClaimTypes.ZonePeriods, $"2019-09-01..2021-06-30={london.Id}"));

        // Act
        var timeline = principal.ZoneTimeline;

        // Assert
        timeline!.Default.Id.Should().Be(TestTimeZones.Kyiv.Id);
        timeline.Periods.Should().Equal(new ZonePeriod(new DateOnly(2019, 9, 1), new DateOnly(2021, 6, 30), london));
        principal.ZoneTimeline.Should().BeSameAs(timeline);
    }

    [Fact]
    public void ZoneTimeline_WithoutPeriods_IsTheDefaultZoneAlone()
    {
        // Arrange & Act
        var timeline = Build(new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TestTimeZones.Kyiv))).ZoneTimeline;

        // Assert
        timeline!.Periods.Should().BeEmpty();
        timeline.Key.Should().Be(TestTimeZones.Kyiv.Id);
    }

    [Fact]
    public void ZoneTimeline_WithoutAZone_IsMissing()
    {
        // Act & Assert
        Build(new Claim(CustomClaimTypes.ZonePeriods, "2019-09-01..2021-06-30=UTC")).ZoneTimeline.Should().BeNull();
    }

    private static UserPrincipal Build(params Claim[] claims) => UserPrincipal.FromClaims(claims);
}
