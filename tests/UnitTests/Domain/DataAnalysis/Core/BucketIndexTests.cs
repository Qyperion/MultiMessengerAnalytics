using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class BucketIndexTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(4.99, 0)]
    [InlineData(5, 1)]
    [InlineData(14.99, 1)]
    [InlineData(15, 2)]
    public void OfMinutes_PutsAValueOnABound_IntoTheBucketThatStartsThere(double minutes, int expected) =>
        BucketIndex.OfMinutes(minutes, StatisticsConstants.Sessions.DurationBuckets).Should().Be(expected);

    [Fact]
    public void OfMinutes_CountsEveryValue_ExactlyAsTheHistogramDoes()
    {
        // Arrange
        var thresholds = StatisticsConstants.Replies.TimeBuckets;
        double[] minutes = [0, 0.5, 1, 4.9, 5, 29, 60, 61, 1440, 100_000];

        // Act
        var counted = MinuteHistogram.Count(minutes, thresholds).Select(bar => bar.Count);
        var indexed = new int[thresholds.UpperBounds.Count + 1];
        foreach (double value in minutes)
            indexed[BucketIndex.OfMinutes(value, thresholds)]++;

        // Assert
        indexed.Should().Equal(counted);
    }

    [Fact]
    public void OfMinutes_PutsAValueFromTheLastBound_IntoTheOpenBar()
    {
        // Arrange
        var buckets = new MinuteBuckets(5, 15);

        // Act & Assert
        BucketIndex.OfMinutes(14.99, buckets).Should().Be(1);
        BucketIndex.OfMinutes(15, buckets).Should().Be(2);
        BucketIndex.OfMinutes(100_000, buckets).Should().Be(2);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1.5, 1)]
    [InlineData(5, 1)]
    [InlineData(5.5, 2)]
    [InlineData(15, 2)]
    [InlineData(16, 3)]
    [InlineData(200, 4)]
    [InlineData(201, 5)]
    public void OfSessionLength_KeepsACountOnABound_InTheBucketThatEndsThere(double messages, int expected) =>
        BucketIndex.OfSessionLength(messages).Should().Be(expected);

    [Fact]
    public void OfViews_TakesTheLowerBoundIn_AndTheUpperBoundOut()
    {
        // Arrange
        ViewsDistributionBucket[] bands =
        [
            new() { LowerBound = 100, UpperBoundExclusive = 200, PostCount = 3 },
            new() { LowerBound = 200, UpperBoundExclusive = 500, PostCount = 0 },
            new() { LowerBound = 500, UpperBoundExclusive = 1000, PostCount = 1 },
        ];

        // Act & Assert
        BucketIndex.OfViews(100, bands).Should().Be(0);
        BucketIndex.OfViews(199.5, bands).Should().Be(0);
        BucketIndex.OfViews(200, bands).Should().Be(1);
        BucketIndex.OfViews(999, bands).Should().Be(2);
        BucketIndex.OfViews(99, bands).Should().BeNull();
        BucketIndex.OfViews(1000, bands).Should().BeNull();
    }
}
