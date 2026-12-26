using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class ChannelAnalysisResultTests
{
    private static List<Message> Corpus() =>
    [
        Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), text: "telegram launch #news 🚀", views: 500, forwards: 10,
            comments: 3, reactions: [React("👍", 8)], media: MediaType.Photo),
        Post("p2", new DateTime(2024, 1, 2, 10, 0, 0), text: "telegram update with more words here",
            views: 1500, forwards: 40, comments: 12, reactions: [React("❤️", 20), React("🔥", 5)]),
        Post("p3", new DateTime(2024, 1, 3, 11, 0, 0), text: "short note", views: 300, reactions: [React("👍", 2)]),
    ];

    [Theory]
    [InlineData(SourceData.All)]
    [InlineData(SourceData.None)]
    public void Constructor_SetsEveryPropertyNotDeclaredNullable(SourceData knownData)
    {
        // Act
        var result = new ChannelAnalysisResult("chan1", "My Channel", Corpus(), new StatisticsConfiguration { KnownData = knownData });

        // Assert
        NonNullableProperties.Of(typeof(ChannelAnalysisResult)).Select(property => property.Name).Should()
            .Contain(nameof(ChannelAnalysisResult.Highlights));
        NonNullableProperties.HoldingNullIn(result).Should().BeEmpty();
    }

    [Fact]
    public void ReusedChannelScope_IsPopulated_FromAnEmptyAuthorCorpus()
    {
        // Arrange
        var messages = Corpus();

        // Act
        var result = new ChannelAnalysisResult("chan1", "My Channel", messages, new StatisticsConfiguration());

        // Assert
        result.ChannelStatistics.Should().NotBeNull();
        result.ChannelStatistics.CountStatistics.MessagesCount.Should().Be(3);
        result.ChannelStatistics.WordsStatistics.WordsCounts.Should().NotBeEmpty();
        result.ChannelStatistics.DateStatistics.FirstMessageDate.Should().Be(new DateTime(2024, 1, 1, 9, 0, 0));
    }

    [Fact]
    public void BiggestDayAndStreak_FollowTheConfiguredDayBoundary()
    {
        // Arrange — a post on the 1st, three in the small hours of the 3rd, one at its noon.
        var messages = new List<Message>
        {
            Post("evening", new DateTime(2024, 1, 1, 22, 0, 0)),
            Post("night1", new DateTime(2024, 1, 3, 1, 0, 0)),
            Post("night2", new DateTime(2024, 1, 3, 2, 0, 0)),
            Post("night3", new DateTime(2024, 1, 3, 3, 0, 0)),
            Post("noon", new DateTime(2024, 1, 3, 12, 0, 0)),
        };

        // Act
        var withBoundary = new ChannelAnalysisResult("chan1", "My Channel", messages,
            new StatisticsConfiguration { DayBoundary = DayBoundary.Default });
        var atMidnight = new ChannelAnalysisResult("chan1", "My Channel", messages,
            new StatisticsConfiguration { DayBoundary = DayBoundary.Midnight });

        // Assert
        withBoundary.Highlights.BiggestDay!.Date.Should().Be(new DateTime(2024, 1, 2));
        withBoundary.Highlights.BiggestDay.MessagesCount.Should().Be(3);
        withBoundary.Highlights.LongestStreak.Should().Be(new TimePeriod(new DateTime(2024, 1, 1), new DateTime(2024, 1, 3)));
        withBoundary.Highlights.LongestSilence.Should().BeNull();

        atMidnight.Highlights.BiggestDay!.Date.Should().Be(new DateTime(2024, 1, 3));
        atMidnight.Highlights.BiggestDay.MessagesCount.Should().Be(4);
        atMidnight.Highlights.LongestStreak!.PeriodDuration.Should().Be(1);
        atMidnight.Highlights.LongestSilence.Should().Be(new TimePeriod(new DateTime(2024, 1, 2), new DateTime(2024, 1, 2)));
    }

    [Fact]
    public void Constructor_WiresEveryModule_AndPassesThroughIdentityAndCounterContext()
    {
        // Arrange
        var messages = Corpus();
        var fetchedAt = new DateTime(2024, 6, 1, 0, 0, 0);

        // Act
        var result = new ChannelAnalysisResult(
            "chan1", "My Channel", messages, new StatisticsConfiguration(), subscribersCount: 1000, countersFetchedAt: fetchedAt);

        // Assert
        result.TargetChannelId.Should().Be("chan1");
        result.TargetChannelName.Should().Be("My Channel");
        result.SubscribersCount.Should().Be(1000);
        result.CountersFetchedAt.Should().Be(fetchedAt);

        result.BaseChartStatistics.Should().NotBeNull();
        result.PostPerformance.Should().NotBeNull();
        result.Engagement.Should().NotBeNull();
        result.PostTiming.Should().NotBeNull();
        result.Authors.Should().NotBeNull();
        result.Authors.Authors.Single().IsChannelPseudoAuthor.Should().BeTrue();
        result.Trends.Should().NotBeNull();
        result.Highlights.Should().NotBeNull();

        // meanViews (500 + 1500 + 300) / 3 = 766.67 ÷ 1000 subscribers.
        result.Engagement.OverallEngagementReachRate.Should().BeApproximately(766.6666667 / 1000, 1e-6);
        result.PostPerformance.TopByViews[0].PostId.Should().Be("p2");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void SubscribersCount_IsNullWhereTheSourceDoesNotTellIt(int? told)
    {
        // Act
        var result = new ChannelAnalysisResult("chan1", "My Channel", Corpus(), new StatisticsConfiguration(), subscribersCount: told);

        // Assert
        result.SubscribersCount.Should().BeNull();
        result.Engagement.OverallEngagementReachRate.Should().BeNull();
    }

    [Fact]
    public void ServiceRecords_AroundAnAlbum_StayOutOfEveryStatistic_ButInTheMessages()
    {
        // Arrange — the channel is created at 9:00, an album goes out at 10:00 and is pinned a minute later.
        var album = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            ServiceRecord("created", new DateTime(2024, 1, 1, 9, 0, 0)),
            Post("a1", album, text: "release notes", views: 800, media: MediaType.Photo, groupedId: "g"),
            Post("a2", album, views: 800, media: MediaType.Photo, groupedId: "g"),
            ServiceRecord("pinned", album.AddMinutes(1)),
        };

        // Act
        var result = new ChannelAnalysisResult("chan1", "My Channel", messages, new StatisticsConfiguration());

        // Assert
        result.Messages.Should().HaveCount(4);
        result.Posts.Select(post => post.MessageId).Should().Equal("a1", "a2");
        result.ChannelStatistics.CountStatistics.MessagesCount.Should().Be(2);
        result.ChannelStatistics.DateStatistics.FirstMessageDate.Should().Be(album);
        result.FirstCoveredDay.Should().Be(new DateTime(2024, 1, 1));
        result.PostTiming.ByHour[9].PostCount.Should().Be(0);
        result.PostTiming.ByHour[10].PostCount.Should().Be(2);
        result.PostTiming.LongestSilence.Should().BeNull();
        result.ContentPerformance.Categories.Sum(category => category.PostCount).Should().Be(2);
        result.ContentPerformance.Categories.Should().OnlyContain(category => category.MeanViews == 800);
        result.Trends.Summaries[TrendPeriodGrouping.Year].Single().PostsCount.Should().Be(2);
    }

    [Fact]
    public void APostWithoutViews_StaysAPost()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), text: "first", views: 100),
            Post("p2", new DateTime(2024, 1, 2, 9, 0, 0), text: "no counter yet"),
        };

        // Act
        var result = new ChannelAnalysisResult("chan1", "My Channel", messages, new StatisticsConfiguration());

        // Assert
        result.Posts.Should().HaveCount(2);
        result.ChannelStatistics.CountStatistics.MessagesCount.Should().Be(2);
        result.PostTiming.ByWeekday.Sum(day => day.PostCount).Should().Be(2);
    }

    [Fact]
    public void OnlyServiceRecords_ThrowNoPosts()
    {
        // Arrange
        var messages = new List<Message> { ServiceRecord("created", new DateTime(2024, 1, 1, 9, 0, 0)) };

        // Act
        var act = () => new ChannelAnalysisResult("chan1", "My Channel", messages, new StatisticsConfiguration());

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("No posts");
    }

    private static Message ServiceRecord(string id, DateTime date) => new()
    {
        MessageId = id,
        FromId = "chan1",
        Date = date,
        Media = new Media(),
    };

    [Fact]
    public void EmptyCorpus_Throws()
    {
        // Arrange & Act
        var act = () => new ChannelAnalysisResult("chan1", "My Channel", [], new StatisticsConfiguration());

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("No posts");
    }

    [Fact]
    public void Analysis_IsDeterministicAcrossRuns()
    {
        // Arrange
        var first = new ChannelAnalysisResult("chan1", "My Channel", Corpus(), new StatisticsConfiguration(), subscribersCount: 1000);
        var second = new ChannelAnalysisResult("chan1", "My Channel", Corpus(), new StatisticsConfiguration(), subscribersCount: 1000);

        first.PostPerformance.TopByViews.Select(post => post.PostId)
            .Should().Equal(second.PostPerformance.TopByViews.Select(post => post.PostId));

        // Act
        first.Engagement.ReactionsByEmoji.Select(entry => entry.Emoji)
            .Should().Equal(second.Engagement.ReactionsByEmoji.Select(entry => entry.Emoji));

        // Assert
        first.Engagement.OverallEngagementReachRate.Should().Be(second.Engagement.OverallEngagementReachRate);
    }
}
