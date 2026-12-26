using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class PostPerformanceStatisticsTests
{
    [Fact]
    public void Rankings_Distribution_AndViewStats_AreComputedDeterministically()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "a normal length post body about the topic", views: 50),
            Post("p2", new DateTime(2024, 1, 2), text: "another", views: 500),
            Post("p3", new DateTime(2024, 1, 3), text: "viral", views: 5000, forwards: 100),
            Post("p4", new DateTime(2024, 1, 4), text: "shared", views: 150, forwards: 30),
            Post("p5", new DateTime(2024, 1, 5), text: "no counters"),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Descending by views; the null-view post is excluded, not ranked as zero.

        // Assert
        stats.TopByViews.Select(post => post.PostId).Should().Equal("p3", "p2", "p4", "p1");
        stats.PostsWithViews.Should().Be(4);
        stats.MeanViews.Should().Be(1425);
        stats.MedianViews.Should().Be(325);

        stats.TopByForwards.Select(post => post.PostId).Should().Equal("p3", "p4");

        // Virality = forwards ÷ views, floor-gated (default floor 100): p4 (0.2) beats p3 (0.02).
        stats.TopByVirality.Select(post => post.PostId).Should().Equal("p4", "p3");
        stats.TopByVirality[0].Virality.Should().BeApproximately(0.2, 1e-9);

        BucketCount(stats, 0).Should().Be(1);
        BucketCount(stats, 100).Should().Be(1);
        BucketCount(stats, 500).Should().Be(1);
        BucketCount(stats, 5_000).Should().Be(1);
    }

    [Fact]
    public void ViewStats_CountAReportedZero_ButNotAMissingCounter()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("zero", new DateTime(2024, 1, 1), views: 0),
            Post("hundred", new DateTime(2024, 1, 2), views: 100),
            Post("none", new DateTime(2024, 1, 3)),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.PostsWithViews.Should().Be(2);
        stats.MeanViews.Should().Be(50);
        stats.MedianViews.Should().Be(50);
        BucketCount(stats, 0).Should().Be(1);
        BucketCount(stats, 100).Should().Be(1);
        stats.TopByViews.Select(post => post.PostId).Should().Equal("hundred");
    }

    [Fact]
    public void ViewsDistribution_StepsTwiceAndTwoAndAHalfTimes_FromTheLowestToTheHighestBandWithAPost()
    {
        // Arrange
        var messages = new[] { 350, 1_200, 1_900, 40_000 }
            .Select((views, index) => Post($"p{index}", new DateTime(2024, 1, 1).AddDays(index), views: views))
            .ToList();

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.ViewsDistribution.Select(bucket => bucket.LowerBound).Should()
            .Equal(200, 500, 1_000, 2_000, 5_000, 10_000, 20_000);
        stats.ViewsDistribution[^1].UpperBoundExclusive.Should().Be(50_000);
        stats.ViewsDistribution.Select(bucket => bucket.PostCount).Should().Equal(1, 0, 2, 0, 0, 0, 1);
    }

    [Fact]
    public void ViewsDistribution_ABandsUpperBoundBelongsToTheNextBand()
    {
        // Arrange
        var messages = new[] { 99, 100, 199, 200 }
            .Select((views, index) => Post($"p{index}", new DateTime(2024, 1, 1).AddDays(index), views: views))
            .ToList();

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.ViewsDistribution.Select(bucket => (bucket.LowerBound, bucket.UpperBoundExclusive, bucket.PostCount))
            .Should().Equal((0L, 100L, 1), (100L, 200L, 2), (200L, 500L, 1));
    }

    [Fact]
    public void RankingsAndViewStats_CountAnAlbumOnce_AsItsCaptionedElement()
    {
        // Arrange
        var albumDate = new DateTime(2024, 4, 14, 17, 46, 0);
        var messages = new List<Message>
        {
            Post("a1", albumDate, views: 900, forwards: 40, media: MediaType.Photo, groupedId: "g1"),
            Post("a2", albumDate, text: "Knowledge tree", views: 900, forwards: 40, media: MediaType.Photo, groupedId: "g1"),
            Post("a3", albumDate, views: 900, forwards: 40, media: MediaType.Photo, groupedId: "g1"),
            Post("s1", new DateTime(2024, 4, 15), text: "single", views: 500, forwards: 10),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.TopByViews.Select(post => post.PostId).Should().Equal("a2", "s1");
        stats.TopByViews[0].TextPreview.Should().Be("Knowledge tree");
        stats.TopByViews[0].Views.Should().Be(900);
        stats.TopByForwards.Select(post => post.PostId).Should().Equal("a2", "s1");
        stats.TopByVirality.Select(post => post.PostId).Should().Equal("a2", "s1");
        stats.PostsWithViews.Should().Be(2);
        BucketCount(stats, 500).Should().Be(2);
    }

    [Fact]
    public void ViewStats_TakeTheMostViewsOfAnAlbum_Once()
    {
        // Arrange
        var date = new DateTime(2024, 4, 14, 17, 46, 0);

        // Act
        var stats = AnalysisModules.PostPerformance([.. TenPhotoAlbum(date), Post("single", date.AddDays(1), views: 1_000)]);

        // Assert
        stats.PostsWithViews.Should().Be(2);
        stats.MeanViews.Should().Be(50_500);
        stats.MedianViews.Should().Be(50_500);
        BucketCount(stats, 100_000).Should().Be(1);
        BucketCount(stats, 50_000).Should().Be(0);
        stats.ViewsDistribution.Sum(bucket => bucket.PostCount).Should().Be(2);
    }

    [Fact]
    public void Rankings_AlbumWithoutACaption_IsItsFirstElement_CarryingEachCountersMaximum()
    {
        // Arrange
        var albumDate = new DateTime(2024, 5, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            Post("b2", albumDate, views: 120, forwards: 5, reactions: [React("👍", 3)], groupedId: "g2"),
            Post("b1", albumDate, views: 100, groupedId: "g2"),
            Post("b3", albumDate, comments: 2, groupedId: "g2"),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        var album = stats.TopByViews.Should().ContainSingle().Subject;
        album.PostId.Should().Be("b1");
        album.Views.Should().Be(120);
        album.ForwardsCount.Should().Be(5);
        album.ReactionsCount.Should().Be(3);
        album.CommentsCount.Should().Be(2);
        stats.TopByComments.Select(post => post.PostId).Should().Equal("b1");
    }

    [Fact]
    public void Rankings_AlbumWithoutACaption_IsItsFirstElementBySentOrder_NotByTheTextOfItsId()
    {
        // Arrange
        var albumDate = new DateTime(2024, 5, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            Post("100", albumDate, views: 50, groupedId: "g3"),
            Post("101", albumDate, views: 50, groupedId: "g3"),
            Post("99", albumDate, views: 50, groupedId: "g3"),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.TopByViews.Should().ContainSingle().Which.PostId.Should().Be("99");
    }

    [Fact]
    public void TopByViews_TieBreaksByEarliestDateThenOrdinalId()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("b", new DateTime(2024, 1, 1, 9, 1, 0), views: 100),
            Post("a", new DateTime(2024, 1, 1, 9, 0, 0), views: 100),
            Post("c", new DateTime(2024, 1, 1, 9, 0, 0), views: 100),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Equal views: earlier date first ("a"/"c" at 9:00 before "b" at 9:01), then ordinal id ("a" before "c").

        // Assert
        stats.TopByViews.Select(post => post.PostId).Should().Equal("a", "c", "b");
    }

    [Fact]
    public void TopPostsCount_CapsEachRanking()
    {
        // Arrange
        var configuration = new StatisticsConfiguration { TopPostsCount = 2 };
        var messages = Enumerable.Range(1, 5)
            .Select(index => Post($"p{index}", new DateTime(2024, 1, index), views: index * 100))
            .ToList();

        // Act
        var stats = AnalysisModules.PostPerformance(messages, configuration);

        // Assert
        stats.TopByViews.Should().HaveCount(2);
        stats.TopByViews.Select(post => post.PostId).Should().Equal("p5", "p4");
    }

    [Fact]
    public void AllNullCounters_DegradeToEmptyRankingsAndNullViewStats()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "no counters here"),
            Post("p2", new DateTime(2024, 1, 2), text: "still none"),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.TopByViews.Should().BeEmpty();
        stats.TopByForwards.Should().BeEmpty();
        stats.TopByReactions.Should().BeEmpty();
        stats.TopByComments.Should().BeEmpty();
        stats.TopByVirality.Should().BeEmpty();
        stats.ViewsDistribution.Should().BeEmpty();
        stats.PostsWithViews.Should().Be(0);
        stats.MeanViews.Should().BeNull();
        stats.MedianViews.Should().BeNull();
    }

    [Fact]
    public void MedianViews_TwoCountersPastHalfOfIntMax_DoNotOverflow()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), views: 2_000_000_000),
            Post("p2", new DateTime(2024, 1, 2), views: 2_000_000_000),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.MedianViews.Should().Be(2_000_000_000);
    }

    [Fact]
    public void Projection_CarriesCompositionCategory()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("photo", new DateTime(2024, 1, 1), views: 1000, media: MediaType.Photo),
        };

        // Act
        var stats = AnalysisModules.PostPerformance(messages);

        // Assert
        stats.TopByViews.Should().ContainSingle();
        stats.TopByViews[0].Category.Should().Be(MessageCompositionCategory.Media);
    }

    private static int BucketCount(PostPerformanceStatistics stats, long lowerBound) =>
        stats.ViewsDistribution.Single(bucket => bucket.LowerBound == lowerBound).PostCount;
}
