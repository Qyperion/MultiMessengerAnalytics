using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Global;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalDownloadEstimateTests
{
    [Fact]
    public void HowLong_ARunOfMinutes_IsAboutTheirRange()
    {
        // Arrange
        var duration = TimeSpan.FromMinutes(23);

        // Act & Assert
        GlobalDownloadEstimate.HowLong(duration).Should().Be($"about {duration.FormatEstimateRange()}");
        GlobalDownloadEstimate.HowLong(duration, opensSentence: true).Should().Be($"About {duration.FormatEstimateRange()}");
    }

    [Fact]
    public void HowLong_UnderAMinute_SaysSo() =>
        GlobalDownloadEstimate.HowLong(TimeSpan.FromSeconds(40), opensSentence: true).Should().Be("Under a minute");
}
