using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Auth.Models;

public class TimeZoneClaimTests
{
    [Fact]
    public void ValueOf_IsTheZonesIdAlone()
    {
        // Act & Assert
        TimeZoneClaim.ValueOf(TestTimeZones.Kyiv).Should().Be(TestTimeZones.Kyiv.Id);
    }

    [Fact]
    public void Parse_TheIdItWrote_GivesTheSameZone()
    {
        // Act
        var zone = TimeZoneClaim.Parse(TimeZoneClaim.ValueOf(TestTimeZones.Kyiv));

        // Assert
        zone!.Id.Should().Be(TestTimeZones.Kyiv.Id);
        zone.HasSameRules(TestTimeZones.Kyiv).Should().BeTrue();
    }

    [Fact]
    public void Parse_TheUtcId_GivesUtc()
    {
        // Act & Assert
        TimeZoneClaim.Parse(TimeZoneInfo.Utc.Id).Should().Be(TimeZoneInfo.Utc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_WithoutAValue_GivesNoZone(string? value)
    {
        // Act & Assert
        TimeZoneClaim.Parse(value).Should().BeNull();
    }

    [Fact]
    public void Parse_AnIdThisHostDoesNotKnow_GivesTheHostZone()
    {
        // Act & Assert
        TimeZoneClaim.Parse("Not/AZone").Should().Be(TimeZoneInfo.Local);
    }
}
