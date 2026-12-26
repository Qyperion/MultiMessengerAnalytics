using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class MinuteBucketsTests
{
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 0, 5 })]
    [InlineData(new[] { 5, 5 })]
    [InlineData(new[] { 15, 5 })]
    public void Bounds_ArePositiveAndAscending(int[] bounds)
    {
        // Act
        var create = () => new MinuteBuckets(bounds);

        // Assert
        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Histogram_GivesEveryBarItsBounds_AndLeavesTheLastOneOpen()
    {
        // Act
        var bars = MinuteHistogram.Count([0, 4.99, 5, 30, 1_000], new MinuteBuckets(5, 30));

        // Assert
        bars.Should().Equal(
            new MinuteBucket(0, 5, 2),
            new MinuteBucket(5, 30, 1),
            new MinuteBucket(30, null, 2));
    }
}
