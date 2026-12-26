using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages;

public class AboutTests
{
    [Fact]
    public void FirstLoadAnswer_TellsTheRateAndTheExampleChat_FromTheDownloadEstimate()
    {
        // Act & Assert
        Probe.Rate.Should().Be("7\u00A0000");
        Probe.ChatSize.Should().Be("20\u00A0000");
        Probe.ChatTime.Should().Be("3 minutes");
    }

    [Fact]
    public void DayStartQuestion_NamesTheDefaultDayStart() =>
        Probe.DayStart.Should().Be("04:00");

    private sealed class Probe : AboutComponent
    {
        public static string Rate => DownloadRate;
        public static string ChatSize => ExampleChatSize;
        public static string ChatTime => ExampleChatTime;
        public static string DayStart => DefaultDayStart;
    }
}
