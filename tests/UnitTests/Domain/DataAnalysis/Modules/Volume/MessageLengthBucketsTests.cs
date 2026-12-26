using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Volume;

public class MessageLengthBucketsTests
{
    private static int[] Histogram(int maxLength, Func<int, int> messagesAt) =>
        [.. Enumerable.Range(0, maxLength + 1).Select(length => length == 0 ? 0 : messagesAt(length))];

    [Fact]
    public void EqualFrequencyRanges_CoverEveryLengthOnce_InAscendingOrder()
    {
        // Arrange — 40 messages at each of the lengths 1..100.
        var histogram = Histogram(100, _ => 40);

        // Act
        var ranges = MessageLengthBuckets.EqualFrequencyRanges(histogram);

        // Assert
        ranges.Should().HaveCount(MessageLengthBuckets.MaxBucketCount);
        ranges[0].From.Should().Be(1);
        ranges[^1].To.Should().Be(100);
        for (int i = 1; i < ranges.Count; i++)
            ranges[i].From.Should().Be(ranges[i - 1].To + 1);
    }

    [Fact]
    public void EqualFrequencyRanges_FoldALongThinTailIntoTheLastRange()
    {
        // Arrange — the mass sits at lengths 1..48; three stray messages reach out to 4000 chars.
        var histogram = Histogram(4000, length => length <= 48 ? 100 : 0);
        histogram[900] = 1;
        histogram[2500] = 1;
        histogram[4000] = 1;

        // Act
        var ranges = MessageLengthBuckets.EqualFrequencyRanges(histogram);

        // Assert
        ranges.Should().HaveCount(MessageLengthBuckets.MaxBucketCount);
        ranges[^2].To.Should().BeLessThanOrEqualTo(48);
        ranges[^1].To.Should().Be(4000);
    }

    [Fact]
    public void EqualFrequencyRanges_AfterOverfullShortRanges_TheLastRangeKeepsAFullShare()
    {
        // Arrange — 2 500 messages, 100 per range: each of the lengths 1..12 overfills a range with 130 messages,
        // the remaining 940 spread thinly over the lengths 13..106.
        var histogram = Histogram(106, length => length <= 12 ? 130 : 10);

        // Act
        var ranges = MessageLengthBuckets.EqualFrequencyRanges(histogram);

        // Assert
        int MessagesIn(MessageLengthRange range) => histogram[range.From..(range.To + 1)].Sum();
        double averageRange = histogram.Sum() / (double)ranges.Count;
        MessagesIn(ranges[^1]).Should().BeGreaterThanOrEqualTo((int)(averageRange / 2));
        ranges[^1].To.Should().Be(106);
    }

    [Fact]
    public void EqualFrequencyRanges_OfAPeakedHistory_NeverNarrowAsTheLengthsGrow_AndKeepEveryMessage()
    {
        // Arrange — most messages around 12 chars, a tail to 300; cut at every quantile, the ranges ran 4, 2, 1, 2, 1, 1…
        var histogram = Histogram(300, length => (int)(3000 * length * Math.Exp(-length / 12.0) / 12) + 1);

        // Act
        var ranges = MessageLengthBuckets.EqualFrequencyRanges(histogram);

        // Assert
        int Width(MessageLengthRange range) => range.To - range.From + 1;
        for (int i = 1; i < ranges.Count; i++)
        {
            ranges[i].From.Should().Be(ranges[i - 1].To + 1);
            Width(ranges[i]).Should().BeGreaterThanOrEqualTo(Width(ranges[i - 1]));
        }
        ranges[0].From.Should().Be(1);
        ranges[^1].To.Should().Be(300);
        ranges.Sum(range => histogram[range.From..(range.To + 1)].Sum()).Should().Be(histogram.Sum());
    }

    [Fact]
    public void EqualFrequencyRanges_ATailNarrowerThanTheRangeBeforeIt_JoinsThatRange()
    {
        // Arrange — one message at each of the lengths 1..60, then 500 at 61 and 500 at 62.
        var histogram = Histogram(62, length => length <= 60 ? 1 : 500);

        // Act
        var ranges = MessageLengthBuckets.EqualFrequencyRanges(histogram);

        // Assert
        ranges.Should().Equal(new MessageLengthRange(1, 62));
    }

    [Fact]
    public void EqualFrequencyRanges_WithFewerMessagesThanRanges_AreEquallyWide()
    {
        // Arrange — five messages, the longest of 80 chars.
        var histogram = Histogram(80, length => length is 4 or 10 or 20 or 40 or 80 ? 1 : 0);

        // Act
        var ranges = MessageLengthBuckets.EqualFrequencyRanges(histogram);

        // Assert
        ranges.Should().HaveCount(20);
        ranges.Should().OnlyContain(range => range.To - range.From == 3);
        ranges[^1].Should().Be(new MessageLengthRange(77, 80));
    }

    [Fact]
    public void EqualFrequencyRanges_OneDominantLength_NeverExceedTheBucketBudget()
    {
        // Arrange
        var histogram = Histogram(2, length => length == 2 ? 5000 : 0);

        // Act
        var ranges = MessageLengthBuckets.EqualFrequencyRanges(histogram);

        // Assert
        ranges.Should().Equal(new MessageLengthRange(1, 2));
    }

    [Fact]
    public void EqualFrequencyRanges_WithoutTextMessages_AreEmpty()
    {
        // Act & Assert
        MessageLengthBuckets.EqualFrequencyRanges([]).Should().BeEmpty();
        MessageLengthBuckets.EqualFrequencyRanges([7]).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, 6, "1–6")]
    [InlineData(475, 4087, "475–4087")]
    [InlineData(3, 3, "3")]
    public void RangeLabel_NamesBothBounds_OrTheSingleLength(int from, int to, string expected)
    {
        // Act & Assert
        new MessageLengthRange(from, to).Label.Should().Be(expected);
    }
}
