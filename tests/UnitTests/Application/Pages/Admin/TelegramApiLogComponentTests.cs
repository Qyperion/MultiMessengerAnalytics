using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Admin;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Admin;

public class TelegramApiLogComponentTests
{
    [Fact]
    public void StatusFilter_OffersEveryStatus_UnderTheLabelItsRowsShow()
    {
        // Act
        var labels = Page.AllStatuses.Select(Page.LabelOf).ToList();

        // Assert
        Page.AllStatuses.Should().BeEquivalentTo(Enum.GetValues<ApiCallStatus>());
        labels.Should().Equal("Success", "Flood wait", "Error", "Canceled");
    }

    [Theory]
    [InlineData(120, 120, false, "120 total")]
    [InlineData(500, 500, false, "500 total")]
    [InlineData(500, 1840, false, "Showing the latest 500 of 1,840")]
    [InlineData(40, 1840, true, "1,840 total")]
    [InlineData(500, 1840, true, "Showing the latest 500 matches · 1,840 total")]
    public void CountLabel_SaysWhenTheListIsCut(int shown, int total, bool filtered, string expected)
    {
        // Arrange
        using var culture = CultureScope.Use("en-US");

        // Act & Assert
        Page.Label(shown, total, filtered).Should().Be(expected);
    }

    private sealed class Page : TelegramApiLogComponent
    {
        public static IReadOnlyList<ApiCallStatus> AllStatuses => Statuses;

        public static string LabelOf(ApiCallStatus status) => StatusLabel(status);

        public static string Label(int shown, int total, bool filtered) => CountLabelOf(shown, total, filtered);
    }
}
