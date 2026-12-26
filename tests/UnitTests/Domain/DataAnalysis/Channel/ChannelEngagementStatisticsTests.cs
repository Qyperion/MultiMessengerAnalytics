using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class ChannelEngagementStatisticsTests
{
    [Fact]
    public void Totals_ReactionBreakdown_RatesAndFunnel_AreComputed()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), views: 1000, forwards: 50, comments: 10,
                reactions: [React("👍", 30), React("❤️", 20)]),
            Post("p2", new DateTime(2024, 1, 2), views: 100, forwards: 5, comments: 2,
                reactions: [React("👍", 10), React("12345", 3, custom: true), React("67890", 2, custom: true), React("⭐", 3)]),
            Post("p3", new DateTime(2024, 1, 3), reactions: [React("🔥", 2)]),
        };

        // Act
        var stats = AnalysisModules.Engagement(messages, subscribersCount: 500);

        // Assert
        stats.TotalViews.Should().Be(1100);
        stats.TotalForwards.Should().Be(55);
        stats.TotalComments.Should().Be(12);
        stats.TotalReactions.Should().Be(70);

        stats.ReactionsByEmoji.Select(entry => entry.Emoji).Should().Equal("👍", "❤️", ReactionRanking.CustomEmojiKey, "⭐", "🔥");
        stats.ReactionsByEmoji.First(entry => entry.Emoji == "👍").Count.Should().Be(40);
        stats.CustomEmojiReactions.Should().Be(5);
        stats.PaidStarReactions.Should().Be(3);

        // meanViews 550 ÷ 500 subscribers.
        stats.OverallEngagementReachRate.Should().BeApproximately(1.1, 1e-9);
        stats.WindowedEngagementReachRate.Should().BeApproximately(1.1, 1e-9);

        // Eligible (views ≥ 100): p1 rate 110/1000 = 0.11, p2 rate 25/100 = 0.25 → mean 0.18.
        stats.EngagementRate.Should().BeApproximately(0.18, 1e-9);
        stats.Funnel.Should().NotBeNull();
        stats.Funnel.ReactedShare.Should().BeApproximately((50.0 / 1000 + 18.0 / 100) / 2, 1e-9);
        stats.Funnel.ForwardedShare.Should().BeApproximately((50.0 / 1000 + 5.0 / 100) / 2, 1e-9);
        stats.CommentRate.Should().BeApproximately((10.0 / 1000 + 2.0 / 100) / 2, 1e-9);
    }

    [Fact]
    public void WindowedReachRate_OfPostsOfOneSecond_TakesTheLaterIdAsTheNewer()
    {
        // Arrange
        var second = new DateTime(2024, 1, 1, 12, 0, 0);
        var messages = new List<Message>
        {
            Post("99", second, views: 100),
            Post("100", second, views: 300),
        };

        // Act
        var stats = AnalysisModules.Engagement(messages, subscribersCount: 100, new StatisticsConfiguration { ErrWindowPosts = 1 });

        // Assert
        stats.WindowedEngagementReachRate.Should().BeApproximately(3, 1e-9);
    }

    [Fact]
    public void ReachRate_IsNull_WhenSubscribersUnknown()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), views: 1000, reactions: [React("👍", 10)]),
        };

        // Act
        var stats = AnalysisModules.Engagement(messages);

        // Assert
        stats.OverallEngagementReachRate.Should().BeNull();
        stats.WindowedEngagementReachRate.Should().BeNull();
        // Engagement rate does not depend on subscribers, so it is still computed.
        stats.EngagementRate.Should().BeApproximately(0.01, 1e-9);
    }

    [Fact]
    public void AllNullViews_DegradeRatesToNull_WithoutNaNOrInfinity()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), reactions: [React("👍", 5)]),
            Post("p2", new DateTime(2024, 1, 2), reactions: [React("❤️", 3)]),
        };

        // Act
        var stats = AnalysisModules.Engagement(messages, subscribersCount: 500);

        // Assert
        stats.TotalViews.Should().BeNull();
        stats.OverallEngagementReachRate.Should().BeNull();
        stats.WindowedEngagementReachRate.Should().BeNull();
        stats.EngagementRate.Should().BeNull();
        stats.Funnel.Should().BeNull();
        stats.CommentRate.Should().BeNull();

        stats.TotalReactions.Should().Be(8);
    }

    [Fact]
    public void RateMetrics_IgnorePostsBelowTheViewFloor()
    {
        // Arrange
        var configuration = new StatisticsConfiguration { MinViewsForRateMetrics = 100 };
        var messages = new List<Message>
        {
            // Below the floor: a huge rate that must not leak into the average.
            Post("low", new DateTime(2024, 1, 1), views: 50, reactions: [React("👍", 100)]),
            Post("high", new DateTime(2024, 1, 2), views: 200, reactions: [React("👍", 20)]),
        };

        // Act
        var stats = AnalysisModules.Engagement(messages, configuration: configuration);

        // Assert
        stats.EngagementRate.Should().BeApproximately(0.1, 1e-9);
    }

    [Fact]
    public void EveryFigure_TakesAnAlbumOnce_WhicheverPhotoHoldsItsCounters()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1, 10, 0, 0);
        List<Message> messages =
        [
            .. TenPhotoAlbum(date),
            Post("single", date.AddDays(1), views: 1_000, forwards: 1, comments: 9, reactions: [React("👍", 10)]),
        ];

        // Act
        var stats = AnalysisModules.Engagement(messages, subscribersCount: 50_500);

        // Assert
        stats.TotalViews.Should().Be(101_000);
        stats.TotalForwards.Should().Be(51);
        stats.TotalComments.Should().Be(59);
        stats.TotalReactions.Should().Be(910);
        stats.ReactionsByEmoji.Should().ContainSingle().Which.Count.Should().Be(910);

        stats.OverallEngagementReachRate.Should().BeApproximately(1, 1e-9);
        stats.WindowedEngagementReachRate.Should().BeApproximately(1, 1e-9);

        // The album: 900 reactions + 50 comments + 50 forwards over 100 000 views; the single post: 20 over 1 000.
        stats.EngagementRate.Should().BeApproximately((0.01 + 0.02) / 2, 1e-9);
        stats.Funnel.Should().NotBeNull();
        stats.Funnel.ReactedShare.Should().BeApproximately((0.009 + 0.01) / 2, 1e-9);
        stats.Funnel.CommentedShare.Should().BeApproximately((0.0005 + 0.009) / 2, 1e-9);
        stats.Funnel.ForwardedShare.Should().BeApproximately((0.0005 + 0.001) / 2, 1e-9);
        stats.CommentRate.Should().BeApproximately((0.0005 + 0.009) / 2, 1e-9);
    }

    [Fact]
    public void WindowedReachRate_CountsPosts_NotThePhotosOfAnAlbum()
    {
        // Arrange
        var date = new DateTime(2024, 1, 3, 10, 0, 0);
        List<Message> messages =
        [
            Post("older", date.AddDays(-2), views: 9_000_000),
            Post("newer", date.AddDays(-1), views: 300_000),
            .. TenPhotoAlbum(date),
        ];

        // Act
        var stats = AnalysisModules.Engagement(messages, subscribersCount: 100_000, new StatisticsConfiguration { ErrWindowPosts = 2 });

        // Assert
        stats.WindowedEngagementReachRate.Should().BeApproximately(2, 1e-9);
    }
}
