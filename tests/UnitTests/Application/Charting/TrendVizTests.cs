using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class TrendVizTests
{
    [Theory]
    [InlineData(2.5, 1, "2.5 min")]
    [InlineData(0.35, 2, "0.35 min")]
    [InlineData(2, 1, "2 min")]
    [InlineData(30, 0, "30 min")]
    public void AxisTopText_NamesTheEndOfTheAxisInFull(double max, int decimals, string expected)
    {
        // Arrange
        using var culture = CultureScope.Invariant();

        // Act
        var text = TrendViz.AxisTopText(SessionTrendMetric.MedianDurationMinutes, new RoundValueAxis(max, 5, decimals));

        // Assert
        text.Should().Be(expected);
    }

    private static readonly TrendPoint FilledPoint = new()
    {
        PeriodStart = new DateTime(2021, 1, 1),
        MessagesCount = 10,
        TextMessagesCount = 8,
        MeanMessageLength = 12.3,
        MicroSharePercent = 4.5,
        LongSharePercent = 6.7,
        VocabularyRichness = 0.55,
        MeanEmojiPerMessage = 0.2,
        MeanReactionsPerMessage = 0.3,
        ReactionCoveragePercent = 40,
        QuestionSharePercent = 15,
        MonologueSharePercent = 25,
        ActiveDays = 5,
    };

    private static readonly TrendPoint EmptyPoint = new()
    {
        PeriodStart = new DateTime(2021, 2, 1),
    };

    private static readonly SessionTrendPeriod FilledPeriod = new()
    {
        PeriodStart = new DateTime(2021, 1, 1),
        SessionsCount = 12,
        TotalMessages = 80,
        MeanMessagesPerSession = 6.5,
        MedianMessagesPerSession = 5,
        MedianDuration = TimeSpan.FromMinutes(18),
        MedianGapBefore = TimeSpan.FromHours(9),
        SingleMessageSessionSharePercent = 20,
        StarterCountByUserId = new Dictionary<string, int>(),
    };

    private static readonly SessionTrendPeriod EmptyPeriod = new()
    {
        PeriodStart = new DateTime(2021, 2, 1),
        StarterCountByUserId = new Dictionary<string, int>(),
    };

    [Fact]
    public void SelectMetric_FilledPoint_ResolvesEveryMetric()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<TrendMetric>())
            TrendViz.SelectMetric(FilledPoint, metric).Should().NotBeNull($"metric {metric} should resolve on a filled point");
    }

    [Fact]
    public void SelectMetric_EmptyPoint_IsNullExceptActiveDays()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<TrendMetric>())
        {
            var value = TrendViz.SelectMetric(EmptyPoint, metric);
            if (metric == TrendMetric.ActiveDays)
                value.Should().Be(0m, "ActiveDays is an integer count, not a nullable ratio");
            else
                value.Should().BeNull($"metric {metric} has no value on an empty point");
        }
    }

    [Fact]
    public void SelectMetric_RoundsTheUnroundedMetricValue_ToTheMetricsDecimals()
    {
        // Act
        var plotted = Enum.GetValues<TrendMetric>().Select(metric => TrendViz.SelectMetric(FilledPoint, metric));
        var rounded = Enum.GetValues<TrendMetric>()
            .Select(metric => TrendViz.Round(TrendViz.MetricValue(FilledPoint, metric), TrendViz.MetricDecimals(metric)));

        // Assert
        plotted.Should().Equal(rounded);
    }

    [Fact]
    public void SelectSessionMetric_FilledPeriod_ResolvesEveryMetric()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<SessionTrendMetric>())
            TrendViz.SelectSessionMetric(FilledPeriod, metric).Should().NotBeNull($"session metric {metric} should resolve on a filled period");
    }

    [Fact]
    public void SelectSessionMetric_EmptyPeriod_IsAlwaysNull()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<SessionTrendMetric>())
            TrendViz.SelectSessionMetric(EmptyPeriod, metric).Should().BeNull($"session metric {metric} has no value on an empty period");
    }

    [Fact]
    public void MetricLabelAndDescription_AreNonEmptyForEveryMember()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<TrendMetric>())
        {
            TrendViz.MetricLabel(metric).Should().NotBeNullOrWhiteSpace();
            TrendViz.MetricDescription(metric, monologueMinLength: 3).Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void TheShareOfMonologues_NamesTheMessagesARunTakes()
    {
        // Act & Assert
        TrendViz.MetricDescription(TrendMetric.MonologueSharePercent, monologueMinLength: 5)
            .Should().Be("Share of messages in monologues: runs of at least 5 messages by one author.");
    }

    [Fact]
    public void SessionMetricLabelAndDescription_AreNonEmptyForEveryMember()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<SessionTrendMetric>())
        {
            TrendViz.SessionMetricLabel(metric).Should().NotBeNullOrWhiteSpace();
            TrendViz.SessionMetricDescription(metric).Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void IsShare_HoldsForExactlyTheMetricsNamedWithAPercentSign()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<TrendMetric>())
            TrendViz.IsShare(metric).Should().Be(TrendViz.MetricLabel(metric).EndsWith('%'), $"metric {metric}");
        foreach (var metric in Enum.GetValues<SessionTrendMetric>())
            TrendViz.IsShare(metric).Should().Be(TrendViz.SessionMetricLabel(metric).EndsWith('%'), $"session metric {metric}");
    }

    [Fact]
    public void IsMedian_HoldsForExactlyTheSessionMetricsNamedAsMedians()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<SessionTrendMetric>())
            TrendViz.IsMedian(metric).Should().Be(TrendViz.SessionMetricLabel(metric).StartsWith("Median", StringComparison.Ordinal), $"session metric {metric}");
    }

    [Fact]
    public void ApplyPrecision_WritesThePercentSignInTheTooltipOfSharesOnly_AndNeverOnTheAxis()
    {
        // Act
        var shares = TrendViz.ApplyPrecision(CreateChartOptions<TrendChartPoint>(yAxisTitle: "Question rate %", xAxisTitle: "Period"), 1, percent: true);
        var lengths = TrendViz.ApplyPrecision(CreateChartOptions<TrendChartPoint>(yAxisTitle: "Length", xAxisTitle: "Period"), 1);

        // Assert
        shares.Tooltip.Y.Formatter.Should().Contain("regionalFormat.numberUpTo(val, 1) + '%'");
        shares.Yaxis[0].Labels.Formatter.Should().NotContain("'%'");
        lengths.Tooltip.Y.Formatter.Should().Contain("regionalFormat.numberUpTo(val, 1)").And.NotContain("'%'");
    }

    public static TheoryData<double, int, decimal> RoundedValues => new()
    {
        { 1.2345, 2, 1.23m },
        { 2.0, 0, 2m },
        { 0.5559, 3, 0.556m },
        { 2.675, 2, 2.68m },
        { 1.015, 2, 1.02m },
    };

    [Theory]
    [MemberData(nameof(RoundedValues))]
    public void Round_RoundsValuePresent(double value, int decimals, decimal expected)
    {
        // Act & Assert
        TrendViz.Round(value, decimals).Should().Be(expected);
    }

    [Fact]
    public void Round_NullValue_StaysNull()
    {
        // Act & Assert
        TrendViz.Round(null, 2).Should().BeNull();
    }

    [Fact]
    public void CategoryColorsAndLabels_CoverEveryCompositionCategory()
    {
        // Act & Assert
        foreach (var category in Enum.GetValues<MessageCompositionCategory>())
        {
            CompositionCategoryColors.ByCategory.Should().ContainKey(category);
            CompositionCategoryColors.ByCategory[category].Should().NotBeNullOrWhiteSpace();
            CompositionCategoryLabels.ByCategory.Should().ContainKey(category);
            CompositionCategoryLabels.ByCategory[category].Should().NotBeNullOrWhiteSpace();
            CompositionCategoryLabels.ForChannels.Should().ContainKey(category);
            CompositionCategoryLabels.ForChannels[category].Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void ChannelLabels_DifferFromTheChatOnes_OnlyInOther()
    {
        // Act
        var differing = Enum.GetValues<MessageCompositionCategory>()
            .Where(category => CompositionCategoryLabels.ForChannels[category] != CompositionCategoryLabels.ByCategory[category]);

        // Assert
        differing.Should().Equal(MessageCompositionCategory.Other);
        CompositionCategoryLabels.ByCategory[MessageCompositionCategory.Other].Should().Be("Service / other");
        CompositionCategoryLabels.ForChannels[MessageCompositionCategory.Other].Should().Be("Other");
    }

    [Fact]
    public void CompositionSeries_NameOtherByTheGivenLabels_ChatLabelsByDefault()
    {
        // Arrange
        IReadOnlyList<CompositionPeriod> periods = [Composition(new DateTime(2021, 1, 1), (MessageCompositionCategory.Other, 1))];

        // Act
        var chat = TrendViz.CompositionSeriesOf(periods, CompositionDisplayMode.Absolute, start => start.ToString("MM", CultureInfo.InvariantCulture));
        var channel = TrendViz.CompositionSeriesOf(
            periods, CompositionDisplayMode.Absolute, start => start.ToString("MM", CultureInfo.InvariantCulture), CompositionCategoryLabels.ForChannels);

        // Assert
        chat.Single().Name.Should().Be("Service / other");
        channel.Single().Name.Should().Be("Other");
    }

    [Fact]
    public void CompositionStack_PutsNormalTextOnTop_AndFaintest()
    {
        // Act
        var order = TrendViz.CompositionStackOrder;
        var fill = TrendViz.CompositionFill(order);

        // Assert
        order.Should().BeEquivalentTo(Enum.GetValues<MessageCompositionCategory>());
        order[^1].Should().Be(MessageCompositionCategory.NormalText);
        var opacities = fill.Opacity.ToList();
        opacities.Should().HaveCount(order.Count);
        opacities[^1].Should().BeLessThan(opacities.Take(order.Count - 1).Min());
    }

    [Fact]
    public void CompositionSeries_StackOnlyTheCategoriesPresent_AsSharesOrCounts_WithAGapForAMonthWithoutMessages()
    {
        // Arrange
        IReadOnlyList<CompositionPeriod> periods =
        [
            Composition(new DateTime(2021, 1, 1), (MessageCompositionCategory.NormalText, 2), (MessageCompositionCategory.Media, 1)),
            Composition(new DateTime(2021, 2, 1)),
        ];

        // Act
        var shares = TrendViz.CompositionSeriesOf(periods, CompositionDisplayMode.Percent, start => start.ToString("MM", CultureInfo.InvariantCulture));
        var counts = TrendViz.CompositionSeriesOf(periods, CompositionDisplayMode.Absolute, start => start.ToString("MM", CultureInfo.InvariantCulture));

        // Assert
        shares.Select(series => series.Category).Should().Equal(MessageCompositionCategory.Media, MessageCompositionCategory.NormalText);
        shares[0].Points.Should().Equal(new TrendChartPoint("01", 33.3m), new TrendChartPoint("02", null));
        shares[1].Points.Should().Equal(new TrendChartPoint("01", 66.7m), new TrendChartPoint("02", null));
        counts[1].Points.Should().Equal(new TrendChartPoint("01", 2m), new TrendChartPoint("02", 0m));
    }

    [Fact]
    public void CompositionShares_OfAMonthBetweenTwoEmptyOnes_DotOnlyTheBandsHoldingAShare()
    {
        // Arrange — media alone in February, January and March empty, then both kinds in April and May.
        IReadOnlyList<CompositionPeriod> periods =
        [
            Composition(new DateTime(2021, 1, 1)),
            Composition(new DateTime(2021, 2, 1), (MessageCompositionCategory.Media, 2)),
            Composition(new DateTime(2021, 3, 1)),
            Composition(new DateTime(2021, 4, 1), (MessageCompositionCategory.Media, 1), (MessageCompositionCategory.NormalText, 1)),
            Composition(new DateTime(2021, 5, 1), (MessageCompositionCategory.NormalText, 1)),
        ];
        var series = TrendViz.CompositionSeriesOf(periods, CompositionDisplayMode.Percent, start => start.ToString("MM", CultureInfo.InvariantCulture));

        // Act
        var options = TrendViz.CompositionOptions(
            series, periods.Count, TrendPeriodGrouping.Month, CompositionDisplayMode.Percent, "Messages", PartialPeriodMarks.None);

        // Assert
        options.Markers.Discrete.Select(marker => (marker.SeriesIndex, marker.DataPointIndex)).Should().Equal((0, 1));
    }

    [Theory]
    [InlineData(new[] { 60, 0, 70 }, new[] { 130 }, new[] { 130 }, TrendPeriodGrouping.Month)]
    [InlineData(new[] { 60, 0, 0, 2 }, new[] { 60, 2 }, new[] { 62 }, TrendPeriodGrouping.Year)]
    [InlineData(new[] { 20, 0, 30, 10 }, new[] { 50, 10, 50 }, new[] { 110 }, TrendPeriodGrouping.Quarter)]
    [InlineData(new[] { 1, 0, 2 }, new[] { 3 }, new[] { 3 }, TrendPeriodGrouping.Year)]
    public void StartingGrouping_IsTheFinestStepWhoseMedianPeriodIsNotFaded_ElseYear(
        int[] months, int[] quarters, int[] years, TrendPeriodGrouping expected)
    {
        // Arrange
        var summaries = new Dictionary<TrendPeriodGrouping, IReadOnlyList<TrendSeries>>
        {
            [TrendPeriodGrouping.Month] = [Chat(months)],
            [TrendPeriodGrouping.Quarter] = [Chat(quarters)],
            [TrendPeriodGrouping.Year] = [Chat(years)],
        };

        // Act
        var grouping = TrendViz.StartingGrouping(summaries);

        // Assert
        grouping.Should().Be(expected);

        static TrendSeries Chat(int[] messages) => new("All", null,
            [.. messages.Select((count, index) => new TrendPoint { PeriodStart = new DateTime(2020 + index, 1, 1), MessagesCount = count })]);
    }

    private static CompositionPeriod Composition(DateTime start, params (MessageCompositionCategory Category, int Count)[] counts)
    {
        var byCategory = Enum.GetValues<MessageCompositionCategory>().ToDictionary(category => category, _ => 0);
        foreach (var (category, count) in counts)
            byCategory[category] = count;
        return new CompositionPeriod { PeriodStart = start, TotalMessages = byCategory.Values.Sum(), Counts = byCategory };
    }
}
