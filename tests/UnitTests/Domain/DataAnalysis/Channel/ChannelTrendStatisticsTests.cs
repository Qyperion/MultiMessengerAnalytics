using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

// Period labels are culture-dependent, so tests pin the culture-neutral PeriodStart, never the label.
public class ChannelTrendStatisticsTests
{
    // Jan has two posts, February and March are silent, April has one — exercises the dense interior periods.
    private static List<Message> Corpus() =>
    [
        Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), text: "hello world", views: 500, forwards: 10, comments: 3,
            reactions: [React("👍", 8)], media: MediaType.Photo),
        Post("p2", new DateTime(2024, 1, 2, 10, 0, 0), text: "a longer update with more words", views: 1500,
            forwards: 40, comments: 12, reactions: [React("❤️", 20), React("🔥", 5)]),
        Post("p3", new DateTime(2024, 4, 3, 11, 0, 0), text: "short note", views: 300, reactions: [React("👍", 2)]),
    ];

    private static List<Message> CorpusWithAnAlbum() => [.. Corpus(), .. TenPhotoAlbum(new DateTime(2024, 4, 5, 12, 0, 0), caption: "ten photos")];

    [Fact]
    public void MonthlySummary_KeepsSilentPeriods_WithZeroCountsAndNullAverages()
    {
        // Arrange & Act
        var points = AnalysisModules.ChannelTrends(Corpus(), subscribersCount: 1000).Summaries[TrendPeriodGrouping.Month];

        // Assert
        points.Select(point => point.PeriodStart).Should().Equal(
            Month(2024, 1), Month(2024, 2), Month(2024, 3), Month(2024, 4));
        points.Select(point => point.PostsCount).Should().Equal(2, 0, 0, 1);

        var february = points[1];
        february.TotalViews.Should().BeNull();
        february.MeanViews.Should().BeNull();
        february.TotalEngagement.Should().Be(0);
        february.EngagementRate.Should().BeNull();
        february.EngagementReachRate.Should().BeNull();
        february.EditedShare.Should().BeNull();
        february.MeanPostLength.Should().BeNull();

        var january = points[0];
        january.TotalViews.Should().Be(2000);
        january.MeanViews.Should().Be(1000);
        january.EngagementReachRate.Should().BeApproximately(1.0, 1e-9); // mean views 1000 ÷ 1000 subscribers
    }

    [Theory]
    [InlineData(TrendPeriodGrouping.Month)]
    [InlineData(TrendPeriodGrouping.Quarter)]
    [InlineData(TrendPeriodGrouping.Year)]
    public void Totals_ConserveAgainstEngagementStatistics_ForEveryGrouping(TrendPeriodGrouping grouping)
    {
        // Arrange & Act
        var messages = CorpusWithAnAlbum();
        var trends = AnalysisModules.ChannelTrends(messages, subscribersCount: 1000);
        var engagement = AnalysisModules.Engagement(messages, subscribersCount: 1000);

        var points = trends.Summaries[grouping];

        // Assert
        points.Sum(point => point.PostsCount).Should().Be(messages.Count);
        points.Sum(point => point.TotalViews ?? 0).Should().Be(engagement.TotalViews);
        points.Sum(point => point.TotalEngagement).Should()
            .Be(engagement.TotalReactions + (engagement.TotalForwards ?? 0) + (engagement.TotalComments ?? 0));
    }

    [Fact]
    public void Counters_TakeAnAlbumOnce_InThePeriodOfItsFirstPhoto_WhileThePostsAreCountedByMessage()
    {
        // Act
        var april = AnalysisModules.ChannelTrends(CorpusWithAnAlbum(), subscribersCount: 1000).Summaries[TrendPeriodGrouping.Month][^1];

        // Assert
        april.PostsCount.Should().Be(11);
        april.TotalViews.Should().Be(100_300);
        april.MeanViews.Should().Be(50_150);
        april.TotalEngagement.Should().Be(1_002);
        april.EngagementRate.Should().BeApproximately((0.01 + 2.0 / 300) / 2, 1e-9);
        april.EngagementReachRate.Should().BeApproximately(50.15, 1e-9);
        april.MeanPostLength.Should().Be(10);
    }

    [Fact]
    public void EngagementRate_AveragesPerPostRatios_OverPostsClearingTheViewFloor()
    {
        // Default view floor 100; both January posts clear it. p1 (8+3+10)/500, p2 (25+12+40)/1500.

        // Arrange & Act
        var january = AnalysisModules.ChannelTrends(Corpus()).Summaries[TrendPeriodGrouping.Month][0];

        double expected = (21.0 / 500 + 77.0 / 1500) / 2;

        // Assert
        january.EngagementRate.Should().BeApproximately(expected, 1e-9);
    }

    [Fact]
    public void ReachRate_IsNull_WhenSubscribersUnknown_ButOtherMetricsStand()
    {
        // Arrange & Act
        var january = AnalysisModules.ChannelTrends(Corpus(), subscribersCount: null).Summaries[TrendPeriodGrouping.Month][0];

        // Assert
        january.EngagementReachRate.Should().BeNull();
        january.MeanViews.Should().Be(1000);
        january.EngagementRate.Should().NotBeNull();
    }

    [Fact]
    public void AllNullCounters_DegradeRatesToNull_WithPostVolumeStillPopulated()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "one", reactions: [React("👍", 5)]),
            Post("p2", new DateTime(2024, 2, 2), text: "two", reactions: [React("❤️", 3)]),
        };

        // Act
        var points = AnalysisModules.ChannelTrends(messages, subscribersCount: 500).Summaries[TrendPeriodGrouping.Month];

        // Assert
        points.Select(point => point.PostsCount).Should().Equal(1, 1);
        points.Should().OnlyContain(point => point.TotalViews == null);
        points.Should().OnlyContain(point => point.MeanViews == null);
        points.Should().OnlyContain(point => point.EngagementRate == null);
        points.Should().OnlyContain(point => point.EngagementReachRate == null);
        // Reactions still count toward engagement even with no views.
        points.Sum(point => point.TotalEngagement).Should().Be(8);
    }

    [Fact]
    public void EditedShareAndMeanPostLength_AreComputedPerPeriod()
    {
        // Arrange
        var edited = Post("edited", new DateTime(2024, 1, 1), text: "aaaa"); // length 4
        edited.EditDate = new DateTime(2024, 1, 5);
        var messages = new List<Message>
        {
            edited,
            Post("plain", new DateTime(2024, 1, 2), text: "bb"), // length 2, not edited
        };

        // Act
        var january = AnalysisModules.ChannelTrends(messages).Summaries[TrendPeriodGrouping.Month].Single();

        // Assert
        january.EditedShare.Should().BeApproximately(0.5, 1e-9);
        january.MeanPostLength.Should().Be(3); // (4 + 2) / 2
    }

    [Fact]
    public void Composition_ClassifiesEachPostIntoExactlyOnePriorityCategory()
    {
        // Arrange
        var month = new DateTime(2024, 1, 10, 12, 0, 0);
        var messages = new List<Message>
        {
            Post("fwd", month, text: "forwarded text", forwarded: true),
            Post("photo", month, text: "caption", media: MediaType.Photo),
            Post("voice", month, media: MediaType.VoiceMsg),
            Post("link", month, text: "look at https://example.com here"),
            Post("emoji", month, text: "😂😂"),
            Post("micro", month, text: "hi"),
            Post("long", month, text: new string('x', 250)),
            Post("normal", month, text: "this is a perfectly normal message"),
        };

        // Act
        var period = AnalysisModules.ChannelTrends(messages).Composition[TrendPeriodGrouping.Month].Single();

        // Assert
        period.TotalMessages.Should().Be(8);
        period.Counts[MessageCompositionCategory.Forwarded].Should().Be(1);
        period.Counts[MessageCompositionCategory.Media].Should().Be(1);
        period.Counts[MessageCompositionCategory.VoiceVideo].Should().Be(1);
        period.Counts[MessageCompositionCategory.Link].Should().Be(1);
        period.Counts[MessageCompositionCategory.EmojiOnly].Should().Be(1);
        period.Counts[MessageCompositionCategory.MicroText].Should().Be(1);
        period.Counts[MessageCompositionCategory.LongText].Should().Be(1);
        period.Counts[MessageCompositionCategory.NormalText].Should().Be(1);
        period.Counts.Values.Sum().Should().Be(period.TotalMessages);
    }

    [Fact]
    public void CoarserGroupings_ProduceCoarserPeriodAxes()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("a", new DateTime(2023, 2, 1, 9, 0, 0), text: "a", views: 10),
            Post("b", new DateTime(2024, 8, 1, 9, 0, 0), text: "b", views: 20),
        };

        // Act
        var trends = AnalysisModules.ChannelTrends(messages);

        // 2023 Q1 … 2024 Q3 inclusive = 7 quarters; 2023, 2024 = 2 years.

        // Assert
        trends.Summaries[TrendPeriodGrouping.Quarter].Should().HaveCount(7);
        trends.Summaries[TrendPeriodGrouping.Year].Should().HaveCount(2);
        trends.Composition[TrendPeriodGrouping.Year].Should().HaveCount(2);
    }

    [Fact]
    public void EmptyCorpus_ProducesEmptyButPresentGroupings()
    {
        // Arrange & Act
        var trends = AnalysisModules.ChannelTrends(new List<Message>());

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
        {
            trends.Summaries[grouping].Should().BeEmpty();
            trends.Composition[grouping].Should().BeEmpty();
        }
    }

    [Fact]
    public void SameInputTwice_ProducesIdenticalOutput()
    {
        // Arrange & Act
        var first = AnalysisModules.ChannelTrends(Corpus(), subscribersCount: 1000);
        var second = AnalysisModules.ChannelTrends(Corpus(), subscribersCount: 1000);

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
        {
            first.Summaries[grouping].Should()
                .BeEquivalentTo(second.Summaries[grouping], options => options.WithStrictOrdering());
            first.Composition[grouping].Should()
                .BeEquivalentTo(second.Composition[grouping], options => options.WithStrictOrdering());
        }
    }

    private static DateTime Month(int year, int month) => new(year, month, 1);
}
