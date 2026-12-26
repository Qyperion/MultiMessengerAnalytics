using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class BrowserTimeZoneTests
{
    [Theory]
    [InlineData("Asia/Tokyo", "Tokyo Standard Time", "Asia/Tokyo")]
    [InlineData("Europe/Kyiv", "FLE Standard Time", "Europe/Kyiv")]
    [InlineData("Europe/Kiev", "FLE Standard Time", "Europe/Kyiv")]
    public void Resolve_TheBrowsersIanaZone_ToAZoneThisHostLists(string ianaId, string windowsId, string listedIanaId)
    {
        // Newer Linux tz data moves retired aliases such as Europe/Kiev into an optional package.
        Assert.SkipUnless(TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out _), $"This host does not know {ianaId}.");

        // Arrange
        var expected = TestTimeZones.System(windowsId, listedIanaId);

        // Act
        var zone = BrowserTimeZone.Resolve(ianaId);

        // Assert
        zone.Id.Should().Be(expected.Id);
        TimeZoneInfo.GetSystemTimeZones().Select(listed => listed.Id).Should().Contain(zone.Id, "the Settings picker offers only the listed zones");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Not/AZone")]
    public void Resolve_WithoutAZoneThisHostKnows_FallsBackToTheHostZone(string? ianaId)
    {
        // Act
        var zone = BrowserTimeZone.Resolve(ianaId);

        // Assert
        zone.Should().Be(TimeZoneInfo.Local);
    }
}
