using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class PostTimingStatisticsTests
{
    [Fact]
    public void ByHourAndWeekday_ReportMeanViews_WithNullMeansForEmptyBuckets()
    {
        // Two posts on Monday 09:xx, one on Tuesday 15:00 with no views.

        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), views: 100),
            Post("p2", new DateTime(2024, 1, 1, 9, 30, 0), views: 200),
            Post("p3", new DateTime(2024, 1, 2, 15, 0, 0)),
        };

        // Act
        var stats = AnalysisModules.PostTiming(messages);

        // Assert
        stats.ByHour.Should().HaveCount(24);
        stats.ByWeekday.Should().HaveCount(7);

        var hour9 = stats.ByHour.Single(hour => hour.Hour == 9);
        hour9.PostCount.Should().Be(2);
        hour9.MeanViews.Should().Be(150);

        var hour15 = stats.ByHour.Single(hour => hour.Hour == 15);
        hour15.PostCount.Should().Be(1);
        hour15.MeanViews.Should().BeNull(); // p3 reports no views

        var monday = stats.ByWeekday.Single(day => day.Weekday == DayOfWeek.Monday);
        monday.PostCount.Should().Be(2);
        monday.MeanViews.Should().Be(150);

        var idleHour = stats.ByHour.Single(hour => hour.Hour == 3);
        idleHour.PostCount.Should().Be(0);
        idleHour.MeanViews.Should().BeNull();
    }

    [Fact]
    public void Means_TakeAnAlbumOnce_WhileThePostsAreCountedByMessage()
    {
        // Arrange
        var monday = new DateTime(2024, 1, 1, 9, 0, 0);

        // Act
        var stats = AnalysisModules.PostTiming([.. TenPhotoAlbum(monday), Post("single", monday.AddMinutes(20), views: 1_000, forwards: 20)]);

        // Assert
        var hour = stats.ByHour.Single(hour => hour.Hour == 9);
        hour.PostCount.Should().Be(11);
        hour.AveragedPostCount.Should().Be(2);
        hour.MeanViews.Should().Be(50_500);

        var weekday = stats.ByWeekday.Single(day => day.Weekday == DayOfWeek.Monday);
        weekday.PostCount.Should().Be(11);
        weekday.AveragedPostCount.Should().Be(2);
        weekday.MeanViews.Should().Be(50_500);
    }

    [Fact]
    public void Cadence_BucketsGaps_AndFindsLongestSilence()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("t0", new DateTime(2024, 1, 1, 0, 0, 0)),
            Post("t1", new DateTime(2024, 1, 1, 0, 30, 0)),  // +30m
            Post("t2", new DateTime(2024, 1, 1, 4, 30, 0)),  // +4h
            Post("t3", new DateTime(2024, 1, 3, 4, 30, 0)),  // +48h
            Post("t4", new DateTime(2024, 1, 15, 4, 30, 0)), // +12d
        };

        // Act
        var stats = AnalysisModules.PostTiming(messages);

        // Assert
        stats.GapDistribution.Select(bar => bar.FromMinutes).Should().Equal(0, 60, 60 * 6, 60 * 24, 60 * 24 * 7);
        stats.GapDistribution.Select(bar => bar.Count).Should().Equal(1, 1, 0, 1, 1);

        stats.LongestSilence.Should().NotBeNull();
        stats.LongestSilence.Duration.Should().Be(TimeSpan.FromDays(12));
        stats.LongestSilence.Start.Should().Be(new DateTime(2024, 1, 3, 4, 30, 0));
        stats.LongestSilence.End.Should().Be(new DateTime(2024, 1, 15, 4, 30, 0));

        // Median of [30m, 4h, 48h, 12d] = mean of the two middles (4h, 48h) = 26h.
        stats.MedianGap.Should().Be(TimeSpan.FromHours(26));
        stats.MeanGap.Should().Be(TimeSpan.FromSeconds(306450)); // (1800 + 14400 + 172800 + 1036800) / 4
    }

    [Fact]
    public void Cadence_GapOnABucketBound_GoesToTheLongerBucket()
    {
        // Arrange
        var start = new DateTime(2024, 1, 1, 0, 0, 0);
        var gaps = new[]
        {
            TimeSpan.FromHours(1) - TimeSpan.FromTicks(1),
            TimeSpan.FromHours(1),
            TimeSpan.FromHours(6),
            TimeSpan.FromHours(24),
            TimeSpan.FromDays(7),
        };
        var messages = new List<Message> { Post("t0", start) };
        foreach (var gap in gaps)
            messages.Add(Post($"t{messages.Count}", messages[^1].Date + gap));

        // Act
        var stats = AnalysisModules.PostTiming(messages);

        // Assert
        stats.GapDistribution.Select(bucket => bucket.Count).Should().Equal(1, 1, 1, 1, 1);
    }

    [Fact]
    public void Cadence_OfAnAlbumADay_IsADay_NotTheSecondBetweenItsPhotos()
    {
        // Arrange
        var firstDay = new DateTime(2024, 1, 1, 9, 0, 0);
        var messages = Enumerable.Range(0, 4).SelectMany(day => Album(day, firstDay.AddDays(day), photos: 4)).ToList();

        // Act
        var stats = AnalysisModules.PostTiming(messages);

        // Assert
        stats.MedianGap.Should().Be(TimeSpan.FromDays(1));
        stats.MeanGap.Should().Be(TimeSpan.FromDays(1));
        stats.GapDistribution.Sum(bucket => bucket.Count).Should().Be(3);
        stats.ByHour.Single(hour => hour.Hour == 9).PostCount.Should().Be(16);
    }

    [Fact]
    public void Cadence_StartsAnAlbumAtItsFirstPhoto()
    {
        // Arrange
        var start = new DateTime(2024, 1, 1, 9, 0, 0);
        List<Message> messages =
        [
            Post("a", start, groupedId: "album"),
            Post("b", start.AddSeconds(2), groupedId: "album"),
            Post("c", start.AddHours(5)),
        ];

        // Act
        var stats = AnalysisModules.PostTiming(messages);

        // Assert
        stats.LongestSilence!.Start.Should().Be(start);
        stats.LongestSilence.Duration.Should().Be(TimeSpan.FromHours(5));
        stats.MedianGap.Should().Be(TimeSpan.FromHours(5));
    }

    [Fact]
    public void OneAlbum_IsOnePost_AndHasNoGaps()
    {
        // Act
        var stats = AnalysisModules.PostTiming([.. Album(1, new DateTime(2024, 1, 1, 9, 0, 0), photos: 3)]);

        // Assert
        stats.GapDistribution.Should().BeEmpty();
        stats.MedianGap.Should().BeNull();
    }

    [Fact]
    public void SinglePost_HasNoGaps()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("only", new DateTime(2024, 1, 1, 9, 0, 0), views: 100),
        };

        // Act
        var stats = AnalysisModules.PostTiming(messages);

        // Assert
        stats.GapDistribution.Should().BeEmpty();
        stats.LongestSilence.Should().BeNull();
        stats.MedianGap.Should().BeNull();
        stats.MeanGap.Should().BeNull();
        stats.ByHour.Single(hour => hour.Hour == 9).PostCount.Should().Be(1);
    }

    private static IEnumerable<Message> Album(int id, DateTime date, int photos) =>
        Enumerable.Range(0, photos).Select(photo => Post($"{id}-{photo}", date, groupedId: $"album-{id}"));
}
