using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class ContentPerformanceStatisticsTests
{
    [Fact]
    public void Categories_AggregateViewsAndEngagementPerCompositionCategory()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1);
        var messages = new List<Message>
        {
            Post("m1", date, media: MediaType.Photo, views: 1000, forwards: 10),
            Post("m2", date, media: MediaType.Photo, views: 500),
            Post("m3", date, media: MediaType.Photo),
            Post("t1", date, text: "just some normal words here for a text message", views: 200),
            Post("f1", date, forwarded: true),
        };

        var stats = AnalysisModules.ContentPerformance(messages);

        // Media (3 posts) leads NormalText (1) and Forwarded (1); ties broken by the category name.

        // Act
        var media = stats.Categories.Single(category => category.Category == MessageCompositionCategory.Media);

        // Assert
        media.PostCount.Should().Be(3);
        media.MeanViews.Should().BeApproximately(750, 1e-9);
        media.MeanEngagement.Should().BeApproximately(10.0 / 3, 1e-9);

        var normalText = stats.Categories.Single(category => category.Category == MessageCompositionCategory.NormalText);
        normalText.MeanViews.Should().BeApproximately(200, 1e-9);

        // A category whose posts never report views yields a null mean, not a zero.
        var forwarded = stats.Categories.Single(category => category.Category == MessageCompositionCategory.Forwarded);
        forwarded.MeanViews.Should().BeNull();

        stats.Categories.Should().BeInDescendingOrder(category => category.PostCount);
    }

    [Fact]
    public void Categories_MeanViews_CountAReportedZero()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1);
        var messages = new List<Message>
        {
            Post("zero", date, media: MediaType.Photo, views: 0),
            Post("hundred", date, media: MediaType.Photo, views: 100),
            Post("none", date, media: MediaType.Photo),
        };

        // Act
        var category = AnalysisModules.ContentPerformance(messages).Categories.Single();

        // Assert
        category.MeanViews.Should().BeApproximately(50, 1e-9);
    }

    [Fact]
    public void Categories_AverageAnAlbumOnce_WhileItsPhotosAreCounted()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1);

        // Act
        var category = AnalysisModules.ContentPerformance(
            [.. TenPhotoAlbum(date), Post("single", date.AddDays(1), media: MediaType.Photo, views: 1_000, forwards: 20)]).Categories.Single();

        // Assert
        category.Category.Should().Be(MessageCompositionCategory.Media);
        category.PostCount.Should().Be(11);
        category.MeanViews.Should().Be(50_500);
        category.MeanEngagement.Should().Be(510);
    }

    [Fact]
    public void Categories_OfAlbumElementsThatDoNotStandForTheirPost_HaveNoAverages()
    {
        // Arrange: an album whose second photo is no longer there.
        var date = new DateTime(2024, 1, 1);
        List<Message> messages =
        [
            Post("a1", date, text: "caption", views: 400, forwards: 5, media: MediaType.Photo, groupedId: "album"),
            Post("a2", date, views: 500, groupedId: "album"),
        ];

        // Act
        var categories = AnalysisModules.ContentPerformance(messages).Categories;

        // Assert
        var photo = categories.Single(category => category.Category == MessageCompositionCategory.Media);
        photo.PostCount.Should().Be(1);
        photo.MeanViews.Should().Be(500);
        photo.MeanEngagement.Should().Be(5);

        var gone = categories.Single(category => category.Category == MessageCompositionCategory.Other);
        gone.PostCount.Should().Be(1);
        gone.MeanViews.Should().BeNull();
        gone.MeanEngagement.Should().BeNull();
    }

    [Fact]
    public void Categories_EmptyCorpus_YieldsNoCategories()
    {
        // Arrange & Act
        var stats = AnalysisModules.ContentPerformance(Array.Empty<Message>());

        // Assert
        stats.Categories.Should().BeEmpty();
    }
}
