using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class PostMetricsTests
{
    private static Message Post(int? comments = null, int? forwards = null, params int[] reactionCounts) => new()
    {
        MessageId = "1",
        Date = new DateTime(2024, 1, 1),
        CommentsCount = comments,
        ForwardsCount = forwards,
        Reactions = [.. reactionCounts.Select((count, index) => new Reaction { Emoji = $"e{index}", Count = count })],
    };

    [Fact]
    public void PaidStarEmoji_IsWhatTheProvidersWriteForAPaidReaction() =>
        PostMetrics.PaidStarEmoji.Should().Be(DtoReaction.PaidStarEmoji);

    [Fact]
    public void ReactionsCount_SumsEveryEmoji()
    {
        Post(reactionCounts: [3, 4]).ReactionsCount.Should().Be(7);
        Post().ReactionsCount.Should().Be(0);
    }

    [Fact]
    public void EngagementActions_AddReactionsCommentsAndForwards()
    {
        AlbumPost.Of([Post(comments: 5, forwards: 2, reactionCounts: [3, 4])]).Single().EngagementActions.Should().Be(14);
        AlbumPost.Of([Post(reactionCounts: [2])]).Single().EngagementActions.Should().Be(2);
    }

    [Fact]
    public void RateViews_KeepOnlyViewsThatClearTheFloor()
    {
        PostMetrics.RateViews(100, viewFloor: 100).Should().Be(100);
        PostMetrics.RateViews(99, viewFloor: 100).Should().BeNull();
        PostMetrics.RateViews(null, viewFloor: 100).Should().BeNull();
    }

    [Fact]
    public void ViewFloor_IsNeverBelowOne()
    {
        PostMetrics.ViewFloor(new StatisticsConfiguration { MinViewsForRateMetrics = 0 }).Should().Be(1);
        PostMetrics.ViewFloor(new StatisticsConfiguration { MinViewsForRateMetrics = 250 }).Should().Be(250);
    }
}
