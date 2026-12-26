using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

/// <summary>Rate and mean metrics are null for a period with no qualifying post: a gap in the chart.</summary>
public enum ChannelTrendMetric
{
    Posts,
    TotalViews,
    MeanViews,
    TotalEngagement,
    EngagementRate,
    EngagementReachRate,
    EditedShare,
    MeanPostLength,
}

public class ChannelTrendsTabComponent : ChannelTabBase
{
    protected TrendPeriodGrouping SelectedGrouping
    {
        get => CardView(TrendPeriodGrouping.Month);
        set => KeepCardView(value);
    }

    protected ChannelTrendMetric SelectedMetric
    {
        get => CardView(ChannelTrendMetric.Posts);
        set => KeepCardView(value);
    }

    protected CompositionDisplayMode CompositionMode
    {
        get => CardView(CompositionDisplayMode.Percent);
        set => KeepCardView(value);
    }

    private ChannelTrendStatistics Trends => Statistics.Trends;

    private IReadOnlyList<ChannelTrendPoint> CurrentPoints => Trends.Summaries[SelectedGrouping];

    protected IEnumerable<ChannelTrendMetric> Metrics => Enum.GetValues<ChannelTrendMetric>().Where(IsAvailable);

    private bool IsAvailable(ChannelTrendMetric metric) => metric switch
    {
        ChannelTrendMetric.Posts or ChannelTrendMetric.MeanPostLength => true,
        ChannelTrendMetric.EditedShare => Tells(SourceData.ExactEdits),
        _ => HasPostCounters,
    };

    protected IReadOnlyList<TrendChartPoint> MetricSeries =>
        GetOrCompute($"{nameof(MetricSeries)}:{SelectedGrouping}:{SelectedMetric}", () => (IReadOnlyList<TrendChartPoint>)CurrentPoints
            .Select(point => new TrendChartPoint(LabelOf(point.PeriodStart), SelectMetricValue(point, SelectedMetric)))
            .ToList());

    /// <summary>A measure no period has a value for would draw an empty chart with an axis of its own making.</summary>
    protected bool HasMetricValues => MetricSeries.Any(point => point.Value is not null);

    protected string NoMetricValuesText => SelectedMetric switch
    {
        ChannelTrendMetric.EngagementRate => $"No {PostsAboveViewFloor}.",
        ChannelTrendMetric.EngagementReachRate when Statistics.SubscribersCount is null =>
            $"{ChannelTableRowViewModel.UnreportedSubscribersHint(AppState.Services.MessengerName)}.",
        ChannelTrendMetric.MeanPostLength => "No text in this channel's posts.",
        _ => "No posts report a view count.",
    };

    protected ApexChartOptions<TrendChartPoint> MetricChartOptions =>
        GetOrCompute($"{nameof(MetricChartOptions)}:{SelectedGrouping}:{SelectedMetric}", BuildMetricOptions);

    private IReadOnlyList<CompositionPeriod> CompositionPeriods => Trends.Composition[SelectedGrouping];

    protected IReadOnlyList<CompositionSeries> CompositionSeriesList =>
        GetOrCompute($"{nameof(CompositionSeriesList)}:{SelectedGrouping}:{CompositionMode}", () =>
            TrendViz.CompositionSeriesOf(CompositionPeriods, CompositionMode, LabelOf, CompositionCategoryLabels.ForChannels));

    protected ApexChartOptions<TrendChartPoint> CompositionChartOptions =>
        GetOrCompute($"{nameof(CompositionChartOptions)}:{SelectedGrouping}:{CompositionMode}", () => ShareCursor(
            TrendViz.CompositionOptions(
                CompositionSeriesList, CompositionPeriods.Count, SelectedGrouping, CompositionMode, "Posts", CompositionPartialPeriods),
            CursorGroup));

    protected PartialPeriodMarks CompositionPartialPeriods => GetOrCompute($"{nameof(CompositionPartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodMarks.Of(CompositionPeriods.Select(period => period.PeriodStart), SelectedGrouping, CoveredDays));

    protected PartialPeriodMarks MetricPartialPeriods => GetOrCompute($"{nameof(MetricPartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodMarks.Of(CurrentPoints.Select(point => point.PeriodStart), SelectedGrouping, CoveredDays));

    private string CursorGroup { get; } = NewCursorGroup();

    protected string CreditedToPublishingDetails =>
        $"{AppState.Services.MessengerName} does not report when a view, reaction, comment or forward arrived, so a period " +
        "shows what its posts drew since. Reach rate divides by today's subscribers, so a grown channel's early periods read low.";

    protected string MetricLabelText => MetricLabel(SelectedMetric);
    protected string MetricDescriptionText => MetricDescription(SelectedMetric);

    private string LabelOf(DateTime periodStart) => PeriodLabel.Format(periodStart, SelectedGrouping);

    private ApexChartOptions<TrendChartPoint> BuildMetricOptions()
    {
        var options = CreateChartOptions<TrendChartPoint>(
            colors: [UserColorsPalette.Primary], yAxisTitle: MetricLabel(SelectedMetric), xAxisTitle: "Period");
        UseSparsePeriodLabels(options, CurrentPoints.Count, SelectedGrouping);
        MarkIsolatedPoints(options, MetricSeries.Select(point => point.Value), UserColorsPalette.Primary);
        MarkPartialPeriods(options, MetricPartialPeriods);
        int decimals = MetricDecimals(SelectedMetric);
        TrendViz.ApplyPrecision(options, decimals, percent: IsShare(SelectedMetric));
        if (decimals > 0)
            UseRoundFractionalAxis(options, TrendViz.PlottedValues(MetricSeries));
        if (IsCount(SelectedMetric))
            StartValueAxisAtZero(options);
        return ShareCursor(options, CursorGroup);
    }

    internal static bool IsCount(ChannelTrendMetric metric) => metric is ChannelTrendMetric.Posts
        or ChannelTrendMetric.TotalViews
        or ChannelTrendMetric.TotalEngagement;

    // Percent metrics are stored as fractions (0..1); the chart shows 0..100.
    private static decimal? SelectMetricValue(ChannelTrendPoint point, ChannelTrendMetric metric) => metric switch
    {
        ChannelTrendMetric.Posts => point.PostsCount,
        ChannelTrendMetric.TotalViews => point.TotalViews,
        ChannelTrendMetric.MeanViews => TrendViz.Round(point.MeanViews, 0),
        ChannelTrendMetric.TotalEngagement => point.TotalEngagement,
        ChannelTrendMetric.EngagementRate => TrendViz.Round(AsPercent(point.EngagementRate), 2),
        ChannelTrendMetric.EngagementReachRate => TrendViz.Round(AsPercent(point.EngagementReachRate), 2),
        ChannelTrendMetric.EditedShare => TrendViz.Round(AsPercent(point.EditedShare), 1),
        ChannelTrendMetric.MeanPostLength => TrendViz.Round(point.MeanPostLength, 0),
        _ => null,
    };

    private static double? AsPercent(double? fraction) => fraction.HasValue ? fraction.Value * 100.0 : null;

    private static int MetricDecimals(ChannelTrendMetric metric) => metric switch
    {
        ChannelTrendMetric.EngagementRate => 2,
        ChannelTrendMetric.EngagementReachRate => 2,
        ChannelTrendMetric.EditedShare => 1,
        _ => 0,
    };

    internal static bool IsShare(ChannelTrendMetric metric) => metric is ChannelTrendMetric.EngagementRate
        or ChannelTrendMetric.EngagementReachRate
        or ChannelTrendMetric.EditedShare;

    protected static string MetricLabel(ChannelTrendMetric metric) => metric switch
    {
        ChannelTrendMetric.Posts => "Posts",
        ChannelTrendMetric.TotalViews => "Total views",
        ChannelTrendMetric.MeanViews => "Average views",
        ChannelTrendMetric.TotalEngagement => "Total engagement",
        ChannelTrendMetric.EngagementRate => "Engagement rate %",
        ChannelTrendMetric.EngagementReachRate => "Reach rate %",
        ChannelTrendMetric.EditedShare => "Edited posts %",
        ChannelTrendMetric.MeanPostLength => "Average post length (chars)",
        _ => metric.ToString(),
    };

    private string MetricDescription(ChannelTrendMetric metric) => metric switch
    {
        ChannelTrendMetric.Posts => "Posts published in the period.",
        ChannelTrendMetric.TotalViews => "Sum of views over the period's posts that report them.",
        ChannelTrendMetric.MeanViews => "Average views over the period's posts that report them.",
        ChannelTrendMetric.TotalEngagement => "Reactions + comments + forwards over the period.",
        ChannelTrendMetric.EngagementRate => $"Average of (reactions + comments + forwards) ÷ views over {PostsAboveViewFloor}.",
        ChannelTrendMetric.EngagementReachRate => "Average views ÷ the current subscriber count — early periods of a grown channel read low.",
        ChannelTrendMetric.EditedShare => "Share of the period's posts that were later edited.",
        ChannelTrendMetric.MeanPostLength => "Average characters over the period's text posts.",
        _ => string.Empty,
    };
}
