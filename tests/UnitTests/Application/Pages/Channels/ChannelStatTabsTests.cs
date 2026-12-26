using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Channels;

public class ChannelStatTabsTests
{
    [Fact]
    public void VisibleFor_AnUnsignedChannel_LeavesOutAuthorsAndDebug()
    {
        // Act
        var keys = ChannelStatTabs.VisibleFor(Channel(postAuthor: string.Empty), showDebug: false).Select(tab => tab.Key);

        // Assert
        keys.Should().Equal("overview", "posts", "engagement", "content", "time", "trends", "highlights", "messages");
    }

    [Fact]
    public void VisibleFor_ASignedChannelWithDebugShown_ListsAuthorsAndDebug()
    {
        // Act
        var keys = ChannelStatTabs.VisibleFor(Channel(postAuthor: "Ann"), showDebug: true).Select(tab => tab.Key);

        // Assert
        keys.Should().Contain(["authors", "debug"]);
        keys.Should().HaveCount(ChannelStatTabs.All.Count);
    }

    [Fact]
    public void EveryTabOfTheSimpleView_NamesATabOfTheTree()
    {
        foreach (var pick in ChannelStatTabs.SimpleView)
        {
            pick.SubTabKey.Should().BeNull();
            ChannelStatTabs.All.Should().ContainSingle(tab => tab.Key == pick.TabKey, pick.TabKey);
        }
    }

    private static ChannelAnalysisResult Channel(string postAuthor) =>
        new("c", "Dev News", [Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), text: "first post", views: 500, postAuthor: postAuthor)],
            new StatisticsConfiguration(), subscribersCount: 10);
}
