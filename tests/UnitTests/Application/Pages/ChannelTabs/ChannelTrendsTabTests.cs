using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelTrendsTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void IsShare_HoldsForExactlyTheMetricsNamedWithAPercentSign()
    {
        // Act & Assert
        foreach (var metric in Enum.GetValues<ChannelTrendMetric>())
            ChannelTrendsTabComponent.IsShare(metric).Should().Be(TrendsProbe.LabelOf(metric).EndsWith('%'), $"metric {metric}");
    }

    [Fact]
    public void MetricChart_WritesThePercentSignInTheTooltipOfAShareMetricOnly()
    {
        // Arrange
        var tab = TrendsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News",
        [
            Post("1", Start, text: "first", views: 1_000),
            Post("2", Start.AddMonths(1), text: "second", views: 2_000),
        ], new StatisticsConfiguration()));

        // Act
        string editedShare = tab.TooltipOf(ChannelTrendMetric.EditedShare);
        string posts = tab.TooltipOf(ChannelTrendMetric.Posts);

        // Assert
        editedShare.Should().Contain("+ '%'");
        posts.Should().NotContain("'%'");
    }

    [Fact]
    public void WithoutPostCountersOrExactEdits_OnlyPostsAndLengthAreOffered()
    {
        // Arrange
        var channel = new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: "first")], new StatisticsConfiguration());

        // Act
        var export = TrendsProbe.Of(channel, ProviderData.None);
        var live = TrendsProbe.Of(channel);

        // Assert
        export.Offered.Should().Equal(ChannelTrendMetric.Posts, ChannelTrendMetric.MeanPostLength);
        live.Offered.Should().Equal(Enum.GetValues<ChannelTrendMetric>());
    }

    [Fact]
    public void MetricChart_StartsTheAxisOfACountAtZero_AndLeavesTheOthersToTheirValues()
    {
        // Arrange — 160 posts in one month, 100 in the next.
        var posts = Enumerable.Range(0, 160).Select(index => Post($"a{index}", Start.AddHours(index), text: "post", views: 1_000))
            .Concat(Enumerable.Range(0, 100).Select(index => Post($"b{index}", Start.AddMonths(1).AddHours(index), text: "post", views: 1_000)))
            .ToList();
        var tab = TrendsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", posts, new StatisticsConfiguration()));

        // Act & Assert
        foreach (var metric in Enum.GetValues<ChannelTrendMetric>())
        {
            var min = tab.AxisMinOf(metric);
            if (ChannelTrendsTabComponent.IsCount(metric))
                min.Should().Be(0, $"metric {metric}");
            else if (metric is ChannelTrendMetric.MeanViews or ChannelTrendMetric.MeanPostLength)
                min.Should().BeNull($"metric {metric}");
        }
    }

    [Fact]
    public void AMeasureNoPeriodHasAValueFor_SaysWhy_InsteadOfDrawingAnEmptyChart()
    {
        // Arrange — two photos, each under the view floor, in a channel whose subscribers are not told.
        var tab = TrendsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News",
        [
            Post("1", Start, views: 40, media: MediaType.Photo),
            Post("2", Start.AddMonths(1), views: 60, media: MediaType.Photo),
        ], new StatisticsConfiguration()));

        // Act & Assert
        tab.EmptyTextOf(ChannelTrendMetric.EngagementRate).Should().Be("No posts with at least 100 views.");
        tab.EmptyTextOf(ChannelTrendMetric.EngagementReachRate).Should().EndWith("doesn't report a subscriber count for this channel.");
        tab.EmptyTextOf(ChannelTrendMetric.MeanPostLength).Should().Be("No text in this channel's posts.");
        tab.EmptyTextOf(ChannelTrendMetric.Posts).Should().BeNull();
        tab.EmptyTextOf(ChannelTrendMetric.MeanViews).Should().BeNull();
    }

    [Fact]
    public void AMeasureOneOfItsPeriodsHasAValueFor_IsDrawn()
    {
        // Arrange — the first month's posts stay under the floor, and one of them alone has a text.
        var tab = TrendsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News",
        [
            Post("1", Start, text: "first", views: 40),
            Post("2", Start.AddMonths(1), views: 1_000, media: MediaType.Photo),
        ], new StatisticsConfiguration(), subscribersCount: 500));

        // Act & Assert
        foreach (var metric in Enum.GetValues<ChannelTrendMetric>())
            tab.EmptyTextOf(metric).Should().BeNull($"metric {metric}");
    }

    [Fact]
    public void PostsWithoutViewCounts_LeaveTheViewMeasuresWithoutAChart()
    {
        // Arrange
        var tab = TrendsProbe.Of(new ChannelAnalysisResult(
            "chan1", "Dev News", [Post("1", Start, text: "first")], new StatisticsConfiguration(), subscribersCount: 500));

        // Act & Assert
        foreach (var metric in new[] { ChannelTrendMetric.TotalViews, ChannelTrendMetric.MeanViews, ChannelTrendMetric.EngagementReachRate })
            tab.EmptyTextOf(metric).Should().Be("No posts report a view count.", $"metric {metric}");
    }

    [Fact]
    public void ARebuiltTab_OpensOnTheStepTheMeasureAndTheModeItWasLeftOn()
    {
        // Arrange
        var channel = new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: "first")], new StatisticsConfiguration());
        var page = new CardViews();
        TrendsProbe.Of(channel, page: page).Chosen =
            (TrendPeriodGrouping.Quarter, ChannelTrendMetric.EngagementRate, CompositionDisplayMode.Absolute);

        // Act
        var rebuilt = TrendsProbe.Of(channel, page: page);

        // Assert
        rebuilt.Chosen.Should().Be((TrendPeriodGrouping.Quarter, ChannelTrendMetric.EngagementRate, CompositionDisplayMode.Absolute));
    }

    private sealed class TrendsProbe : ChannelTrendsTabComponent
    {
        public static TrendsProbe Of(ChannelAnalysisResult statistics, ProviderData? data = null, CardViews? page = null) =>
            new()
            {
                Statistics = statistics.ToldOnly(data ?? ProviderSets.AllData),
                AppState = ProviderAppState.Telling(data ?? ProviderSets.AllData),
                PageCardViews = page,
            };

        public (TrendPeriodGrouping Step, ChannelTrendMetric Measure, CompositionDisplayMode Mode) Chosen
        {
            get => (SelectedGrouping, SelectedMetric, CompositionMode);
            set => (SelectedGrouping, SelectedMetric, CompositionMode) = value;
        }

        public IReadOnlyList<ChannelTrendMetric> Offered => [.. Metrics];

        public static string LabelOf(ChannelTrendMetric metric) => MetricLabel(metric);

        /// <summary>Null when the measure is drawn.</summary>
        public string? EmptyTextOf(ChannelTrendMetric metric)
        {
            SelectedMetric = metric;
            return HasMetricValues ? null : NoMetricValuesText;
        }

        public object? AxisMinOf(ChannelTrendMetric metric)
        {
            SelectedMetric = metric;
            return MetricChartOptions.Yaxis[0].Min;
        }

        public string TooltipOf(ChannelTrendMetric metric)
        {
            SelectedMetric = metric;
            return MetricChartOptions.Tooltip.Y.Formatter;
        }
    }
}
