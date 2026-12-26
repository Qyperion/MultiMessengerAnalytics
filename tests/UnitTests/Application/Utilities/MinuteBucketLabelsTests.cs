using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class MinuteBucketLabelsTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    public static TheoryData<string, MinuteBuckets, string[]> Histograms => new()
    {
        { "sessions", StatisticsConstants.Sessions.DurationBuckets, ["<5 min", "5–15 min", "15–30 min", "30–60 min", "1–3 h", "3–6 h", "≥6 h"] },
        { "edits", StatisticsConstants.Edits.TimeBuckets, ["<1 min", "1–5 min", "5–30 min", "30–60 min", "1–12 h", "12–24 h", "≥24 h"] },
        { "replies", StatisticsConstants.Replies.TimeBuckets, ["<1 min", "1–5 min", "5–30 min", "30 min – 2 h", "2–12 h", "12–24 h", "≥24 h"] },
        { "calls", StatisticsConstants.Calls.DurationBuckets, ["<1 min", "1–5 min", "5–30 min", "30–60 min", "1–3 h", "≥3 h"] },
        { "post gaps", StatisticsConstants.Channel.PostGapBuckets, ["<1 h", "1–6 h", "6–24 h", "1–7 days", "≥7 days"] },
    };

    [Theory]
    [MemberData(nameof(Histograms))]
    public void Of_LabelsEveryHistogramByOneRule(string histogram, MinuteBuckets buckets, string[] expected) =>
        MinuteBucketLabels.Of(MinuteHistogram.Count([], buckets)).Should().Equal(expected, histogram);

    [Fact]
    public void Of_GivesEachBoundItsOwnUnit_WhenTheyShareNone()
    {
        // Arrange
        var bars = MinuteHistogram.Count([], new MinuteBuckets(90, 60 * 36));

        // Act & Assert
        MinuteBucketLabels.Of(bars).Should().Equal("<90 min", "90 min – 36 h", "≥36 h");
    }

    [Fact]
    public void Points_PairEachLabelWithItsCount()
    {
        // Arrange
        var bars = MinuteHistogram.Count([0.5, 3, 3, 70], new MinuteBuckets(1, 5));

        // Act
        var points = MinuteBucketLabels.Points(bars);

        // Assert
        points.Select(point => point.X).Should().Equal("<1 min", "1–5 min", "≥5 min");
        points.Select(point => point.Y).Should().Equal(1, 2, 1);
    }
}
