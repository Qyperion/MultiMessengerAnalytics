using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Volume;

public class ChartStatisticsTests
{
    [Fact]
    public void ChartStatistics_KnownDailyActivity_ShouldCalculateMessageAndCharacterCounts()
    {
        // Arrange
        var baseDate = new DateTime(2024, 1, 1, 10, 0, 0);
        var users = new[]
        {
            new User { Id = "1", FirstName = "Alice" },
            new User { Id = "2", FirstName = "Bob" },
        };
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "1", Date = baseDate, Text = "aa" },
            new Message { MessageId = "2", FromId = "2", Date = baseDate.AddHours(1), Text = "bbb" },
            new Message { MessageId = "3", FromId = "1", Date = baseDate.AddDays(1), Text = "c" },
            new Message { MessageId = "4", FromId = "2", Date = baseDate.AddDays(2), Text = "dddd" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var allMessagesByDay = AllSeries(statistics.ActivityByMessagesChart!, ActivityChartGrouping.Day);
        allMessagesByDay.Points.Select(point => point.Value).Should().Equal(2, 1, 1);

        var allCharsByDay = AllSeries(statistics.ActivityByCharsChart!, ActivityChartGrouping.Day);
        allCharsByDay.Points.Select(point => point.Value).Should().Equal(5, 1, 4);
    }

    // Each `last` sits strictly inside the final window, or a message at its left edge would be missed.
    [Theory]
    [InlineData(ActivityChartGrouping.Week, "2024-01-01T00:00:00", "2024-01-23T00:00:00", new int[] { 1, 0, 0, 1 })]
    [InlineData(ActivityChartGrouping.Month, "2024-01-15T00:00:00", "2024-04-15T00:00:00", new int[] { 1, 0, 0, 1 })]
    [InlineData(ActivityChartGrouping.Quarter, "2024-01-15T00:00:00", "2024-10-15T00:00:00", new int[] { 1, 0, 0, 1 })]
    [InlineData(ActivityChartGrouping.Year, "2022-06-15T00:00:00", "2025-06-15T00:00:00", new int[] { 1, 0, 0, 1 })]
    public void ChartStatistics_SlidingWindowAcrossGroupings_ShouldEmitEmptyWindowsBetweenMessages(
        ActivityChartGrouping grouping, string firstIso, string lastIso, int[] expectedCounts)
    {
        // Arrange
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var first = DateTime.Parse(firstIso, System.Globalization.CultureInfo.InvariantCulture);
        var last = DateTime.Parse(lastIso, System.Globalization.CultureInfo.InvariantCulture);
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = first, Text = "first" },
            new Message { MessageId = "2", FromId = "u1", Date = last, Text = "last" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var series = AllSeries(statistics.ActivityByMessagesChart!, grouping);

        series.Points.Select(p => (int)p.Value).Should().Equal(expectedCounts);
        series.Points.Select(p => p.PeriodStart).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void ChartStatistics_WeekGrouping_WindowsStartOnMonday()
    {
        // Arrange
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var firstDate = new DateTime(2024, 1, 1);
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = firstDate, Text = "x" },
            new Message { MessageId = "2", FromId = "u1", Date = firstDate.AddDays(8), Text = "y" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var weekSeries = AllSeries(statistics.ActivityByMessagesChart!, ActivityChartGrouping.Week);

        weekSeries.Points[0].PeriodStart.Should().Be(new DateTime(2024, 1, 1));
        weekSeries.Points[1].PeriodStart.Should().Be(new DateTime(2024, 1, 8));
    }

    [Fact]
    public void ChartStatistics_QuarterGrouping_WindowsStartOnQuarterBoundaries()
    {
        // Arrange
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = new DateTime(2024, 2, 1), Text = "q1" },
            new Message { MessageId = "2", FromId = "u1", Date = new DateTime(2024, 11, 1), Text = "q4" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var quarterSeries = AllSeries(statistics.ActivityByMessagesChart!, ActivityChartGrouping.Quarter);

        quarterSeries.Points.Should().HaveCount(4);
        quarterSeries.Points[0].PeriodStart.Should().Be(new DateTime(2024, 1, 1));
        quarterSeries.Points[3].PeriodStart.Should().Be(new DateTime(2024, 10, 1));
    }

    [Fact]
    public void ChartStatistics_CharsChart_SlidingWindowAggregatesByLengthAcrossWeeks()
    {
        // Arrange
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var firstDate = new DateTime(2024, 1, 1);
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = firstDate, Text = "aaaa" },
            new Message { MessageId = "2", FromId = "u1", Date = firstDate.AddDays(1), Text = "bb" },
            new Message { MessageId = "3", FromId = "u1", Date = firstDate.AddDays(15), Text = "ccc" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var weekChars = AllSeries(statistics.ActivityByCharsChart!, ActivityChartGrouping.Week);

        weekChars.Points.Select(p => (int)p.Value).Should().Equal(6, 0, 3);
    }

    [Fact]
    public void ChartStatistics_ServiceMessages_AreExcludedFromUserGrouping()
    {
        // Arrange — service messages carry an empty FromId.
        var baseDate = new DateTime(2024, 1, 1, 10, 0, 0);
        var users = new[]
        {
            new User { Id = "1", FirstName = "Alice" },
            new User { Id = "2", FirstName = "Bob" },
        };
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "1", Date = baseDate, Text = "hi" },
            new Message { MessageId = "2", FromId = "2", Date = baseDate.AddHours(1), Text = "hey" },
            new Message { MessageId = "svc1", FromId = string.Empty, Date = baseDate.AddHours(2), Text = "joined" },
            new Message { MessageId = "svc2", FromId = string.Empty, Date = baseDate.AddHours(3), Text = "pinned" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var seriesNames = statistics.ActivityByMessagesChart!
            .Select(s => s[ActivityChartGrouping.Day].SeriesName)
            .ToList();

        seriesNames.Should().BeEquivalentTo([ChartStatistics.AllSeriesName, "Alice", "Bob"]);
        seriesNames.Should().NotContain(string.Empty);
    }

    [Fact]
    public void CharsChart_SharesTheMessagesAxis_WhenTheEdgesHoldNoText()
    {
        // Arrange — a photo on 1 May, text on 2 May, a photo on 3 May.
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = new DateTime(2024, 5, 1, 12, 0, 0), Media = new() { Type = MediaType.Photo } },
            new Message { MessageId = "2", FromId = "u1", Date = new DateTime(2024, 5, 2, 12, 0, 0), Text = "hello" },
            new Message { MessageId = "3", FromId = "u1", Date = new DateTime(2024, 5, 3, 12, 0, 0), Media = new() { Type = MediaType.Photo } },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var messagesDays = AllSeries(statistics.ActivityByMessagesChart!, ActivityChartGrouping.Day).Points;
        var charsDays = AllSeries(statistics.ActivityByCharsChart!, ActivityChartGrouping.Day).Points;
        charsDays.Select(point => point.PeriodStart).Should().Equal(messagesDays.Select(point => point.PeriodStart));
        charsDays.Select(point => point.PeriodStart)
            .Should().Equal(new DateTime(2024, 5, 1), new DateTime(2024, 5, 2), new DateTime(2024, 5, 3));
        charsDays.Select(point => point.Value).Should().Equal(0m, 5m, 0m);
    }

    [Fact]
    public void SlidingWindow_IncludesLastMessageOnAlignedBoundary()
    {
        // Arrange — the last message lands exactly on a window's boundary (2024-12-31 00:00).
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = new DateTime(2024, 1, 15, 12, 0, 0), Text = "first" },
            new Message { MessageId = "2", FromId = "u1", Date = new DateTime(2024, 12, 31, 0, 0, 0), Text = "boundary" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var yearSeries = AllSeries(statistics.ActivityByMessagesChart!, ActivityChartGrouping.Year);

        yearSeries.Points.Should().HaveCount(1);
        yearSeries.Points[0].PeriodStart.Should().Be(new DateTime(2024, 1, 1));
        yearSeries.Points[0].Value.Should().Be(2);
    }

    [Fact]
    public void SlidingWindow_DoesNotSkipFinalBucketByOneSecond()
    {
        // Arrange — the last message at the very start of a day, alone in the last day-bucket.
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var firstDate = new DateTime(2024, 1, 1, 12, 0, 0);
        var lastDate = new DateTime(2024, 1, 3).AddHours(StatisticsConstants.Days.DefaultStartHour);
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = firstDate, Text = "first" },
            new Message { MessageId = "2", FromId = "u1", Date = lastDate, Text = "day start" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var daySeries = AllSeries(statistics.ActivityByMessagesChart!, ActivityChartGrouping.Day);

        daySeries.Points.Should().HaveCount(3);
        daySeries.Points[0].Value.Should().Be(1);
        daySeries.Points[2].Value.Should().Be(1);
    }

    [Fact]
    public void DayPoints_FollowTheDayBoundary_WhileMonthPointsKeepToTheClock()
    {
        // Arrange — a New Year's Eve talk that runs past midnight into January.
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = new DateTime(2023, 12, 31, 22, 0, 0), Text = "eve" },
            new Message { MessageId = "2", FromId = "u1", Date = new DateTime(2024, 1, 1, 1, 0, 0), Text = "night" },
            new Message { MessageId = "3", FromId = "u1", Date = new DateTime(2024, 1, 1, 12, 0, 0), Text = "noon" },
        };
        var context = DialogAnalysisContext.Build(messages, users,
            new StatisticsConfiguration { DayBoundary = DayBoundary.Default });

        // Act
        var all = new ChartStatistics(context).ActivityByMessagesChart!.Single(s => s[ActivityChartGrouping.Day].UserId is null);

        // Assert
        all[ActivityChartGrouping.Day].Points.Select(point => (point.PeriodStart, point.Value))
            .Should().Equal((new DateTime(2023, 12, 31), 2m), (new DateTime(2024, 1, 1), 1m));
        all[ActivityChartGrouping.Month].Points.Select(point => (point.PeriodStart, point.Value))
            .Should().Equal((new DateTime(2023, 12, 1), 1m), (new DateTime(2024, 1, 1), 2m));
    }

    [Fact]
    public void BaseDistribution_TinyInput_ReturnsBoundedCategoryCount()
    {
        // Arrange — 5 messages, each with a unique short length. Histogram-based bucketing would
        // emit 5 (or fewer) buckets with `>` semantics; equal-width fallback keeps the chart bounded.
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var baseDate = new DateTime(2024, 1, 1, 10, 0, 0);
        var lengths = new[] { 4, 10, 20, 40, 80 };
        var messages = lengths
            .Select((len, i) => new Message
            {
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                FromId = "u1",
                Date = baseDate.AddMinutes(i),
                Text = new string('x', len),
            })
            .ToArray();

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var series = statistics.MessagesLengthDistributionByCountChart!
            .Single(s => s.SeriesName == ChartStatistics.AllSeriesName);
        series.Points.Should().NotBeEmpty();
        series.Points.Count.Should().BeLessThanOrEqualTo(25);
        series.Points.Sum(p => p.Y).Should().Be(messages.Length);
    }

    [Fact]
    public void LengthDistributions_RoundPercentagesToTwoDecimalPlaces()
    {
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var date = new DateTime(2024, 1, 1, 12, 0, 0);
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = date, Text = "x" },
            new Message { MessageId = "2", FromId = "u1", Date = date.AddMinutes(1), Text = "example" },
            new Message { MessageId = "3", FromId = "u1", Date = date.AddMinutes(2), Text = "example" },
        };

        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        var messagesByLength = statistics.MessagesLengthDistributionByPercentChart!
            .Single(series => string.Equals(series.SeriesName, ChartStatistics.AllSeriesName, StringComparison.Ordinal));
        var wordsByLength = statistics.WordsLengthDistributionByPercentChart!
            .Single(series => string.Equals(series.SeriesName, ChartStatistics.AllSeriesName, StringComparison.Ordinal));
        messagesByLength.Points.Where(point => point.Y > 0).Select(point => point.Y).Should().Equal(33.33m, 66.67m);
        wordsByLength.Points.Where(point => point.Y > 0).Select(point => point.Y).Should().Equal(33.33m, 66.67m);
    }

    [Fact]
    public void BaseDistribution_SpikyInput_StillReturnsApproximately25Buckets()
    {
        // Arrange — 5000 messages of one length, which must not shrink the distribution to a couple of buckets.
        var users = new[] { new User { Id = "u1", FirstName = "Solo" } };
        var baseDate = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = Enumerable.Range(0, 5000)
            .Select(i => new Message
            {
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                FromId = "u1",
                Date = baseDate.AddMinutes(i),
                Text = "xx",
            })
            .ToArray();

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var series = statistics.MessagesLengthDistributionByCountChart!
            .Single(s => s.SeriesName == ChartStatistics.AllSeriesName);
        series.Points.Should().NotBeEmpty();
        series.Points.Count.Should().BeLessThanOrEqualTo(25);
        series.Points.Sum(p => p.Y).Should().Be(messages.Length);
    }

    [Fact]
    public void ChartStatistics_UnknownFromIds_AreSeparateSeriesKeyedByUserId()
    {
        // Arrange — two distinct unknown FromIds; both fall back to the display name "Deleted Account",
        // but they remain separate series keyed by UserId so per-user numbers do not get merged.
        var baseDate = new DateTime(2024, 1, 1, 10, 0, 0);
        var users = new[] { new User { Id = "u1", FirstName = "Alice" } };
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Date = baseDate, Text = "hi" },
            new Message { MessageId = "2", FromId = "ghost-a", Date = baseDate.AddHours(1), Text = "a-1" },
            new Message { MessageId = "3", FromId = "ghost-b", Date = baseDate.AddHours(2), Text = "b-1" },
            new Message { MessageId = "4", FromId = "ghost-a", Date = baseDate.AddDays(1), Text = "a-2" },
        };

        // Act
        var statistics = new ChartStatistics(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()));

        // Assert
        var daySeries = statistics.ActivityByMessagesChart!
            .Select(s => s[ActivityChartGrouping.Day])
            .ToList();

        daySeries.Select(s => s.UserId).Should().BeEquivalentTo([null, "u1", "ghost-a", "ghost-b"]);

        daySeries.Single(s => s.UserId == "ghost-a").Points.Sum(p => p.Value).Should().Be(2);
        daySeries.Single(s => s.UserId == "ghost-b").Points.Sum(p => p.Value).Should().Be(1);
    }

    private static ActivitySeries AllSeries(IEnumerable<Dictionary<ActivityChartGrouping, ActivitySeries>> chart, ActivityChartGrouping grouping) =>
        chart.Single(series => series[grouping].SeriesName == ChartStatistics.AllSeriesName)[grouping];
}
