using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelDebugTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void BothTiles_CountMessages_AnAlbumByItsPhotos()
    {
        // Arrange — an album of ten photos, a post with views and one without.
        var tab = DebugProbe.Of(new ChannelAnalysisResult("chan1", "Dev News",
        [
            .. TenPhotoAlbum(Start),
            Post("viewed", Start.AddDays(1), text: "viewed", views: 300),
            Post("unviewed", Start.AddDays(2), text: "no counter yet"),
        ], new StatisticsConfiguration()));

        // Act & Assert
        tab.Total.Should().Be("12");
        tab.WithViews.Should().Be(11);
    }

    private sealed class DebugProbe : ChannelDebugTabComponent
    {
        public static DebugProbe Of(ChannelAnalysisResult statistics) =>
            new() { Statistics = statistics, AppState = new ScopedAppState() };

        public string Total => TotalPostsValue;

        public int WithViews => PostsWithViews;
    }
}
