using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;
using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelOverviewTabComponent : ChannelTabBase
{
    protected string PostCountValue => NumberFormat.Integer(Statistics.Posts.Count);
    protected string SubscribersValue => Integer(Statistics.SubscribersCount);
    protected string MeanViewsValue => Compact(Statistics.PostPerformance.MeanViews);
    protected string MedianViewsValue => Compact(Statistics.PostPerformance.MedianViews);
    protected string EngagementRateValue => Percent(Statistics.Engagement.EngagementRate);
    protected string WindowedErrValue => Percent(Statistics.Engagement.WindowedEngagementReachRate);
    protected string OverallErrValue => Percent(Statistics.Engagement.OverallEngagementReachRate);

    protected int ErrWindowPosts => Statistics.Configuration.ErrWindowPosts;

    private CountStatistics Counts => Statistics.ChannelStatistics.CountStatistics;

    protected string TextPostsValue => NumberFormat.Integer(Counts.TextMessagesCount);
    protected string WordsValue => NumberFormat.Integer(Counts.WordsCount);
    protected string CharsValue => NumberFormat.Integer(Counts.CharsCount);
    protected string VocabularyValue => NumberFormat.Integer(Counts.VocabularyDiversity);
    protected string MeanLengthValue => Counts.MeanMessageLength is { } length ? NumberFormat.Average(length) : Placeholder.Missing;
    protected string LongShareValue => Counts.LongMessagesPercentage is { } share ? NumberFormat.PercentValue(share) : Placeholder.Missing;

    protected string LongPostsHint =>
        $"Text posts of {NumberFormat.Quantity(Statistics.Configuration.LongMessageMinLength, "character")} or more, as a share of " +
        "text posts. Content type vs performance counts a long post with media, a forward or a link under that type instead.";

    protected IReadOnlyList<ChartPoint> PostVolumeSeries => Volume.Series;
    protected string PostVolumeGrouping => Volume.Grouping.ToString();

    private (IReadOnlyList<ActivityPoint> Points, IReadOnlyList<ChartPoint> Series, ActivityChartGrouping Grouping) Volume =>
        GetOrCompute(nameof(Volume), BuildVolume);

    // The finest grouping that stays under the chart-point cap.
    private (IReadOnlyList<ActivityPoint> Points, IReadOnlyList<ChartPoint> Series, ActivityChartGrouping Grouping) BuildVolume()
    {
        var perGrouping = Statistics.BaseChartStatistics.ActivityByMessagesChart?.FirstOrDefault();
        if (perGrouping is null)
            return ([], [], ActivityChartGrouping.Month);

        foreach (var grouping in Enum.GetValues<ActivityChartGrouping>())
            if (perGrouping.TryGetValue(grouping, out var series) && series.Points.Count <= Activity.MaxChartPoints)
                return VolumeOf(series.Points, grouping);

        return VolumeOf(perGrouping[ActivityChartGrouping.Year].Points, ActivityChartGrouping.Year);

        static (IReadOnlyList<ActivityPoint>, IReadOnlyList<ChartPoint>, ActivityChartGrouping) VolumeOf(
            IReadOnlyList<ActivityPoint> points, ActivityChartGrouping grouping) =>
            (points, points.ToChartPoints(grouping), grouping);
    }

    protected IReadOnlyList<ChartPoint> ViewsDistributionSeries => GetOrCompute(nameof(ViewsDistributionSeries), () =>
        (IReadOnlyList<ChartPoint>)Statistics.PostPerformance.ViewsDistribution
            .Select(bucket => new ChartPoint { X = ViewsRangeLabel(bucket), Y = bucket.PostCount })
            .ToList());

    private static string ViewsRangeLabel(ViewsDistributionBucket bucket) => bucket.LowerBound == 0
        ? $"<{NumberFormat.Compact(bucket.UpperBoundExclusive)}"
        : $"{NumberFormat.Compact(bucket.LowerBound)} – {NumberFormat.Compact(bucket.UpperBoundExclusive)}";

    protected bool HasViewsDistribution => Statistics.PostPerformance.PostsWithViews > 0;

    protected ApexChartOptions<ChartPoint> VolumeOptions => GetOrCompute(nameof(VolumeOptions), CreateVolumeOptions);

    private ApexChartOptions<ChartPoint> CreateVolumeOptions()
    {
        var options = CreateChartOptions<ChartPoint>(colors: [UserColorsPalette.Primary], yAxisTitle: "Posts", xAxisTitle: "Period");
        var (points, _, grouping) = Volume;
        UseSparsePeriodLabels(options, points.Count, grouping);
        return MarkPartialPeriods(options, VolumePartialPeriods);
    }

    protected PartialPeriodMarks VolumePartialPeriods => GetOrCompute(nameof(VolumePartialPeriods), () =>
        PartialPeriodMarks.Of(Volume.Points.Select(point => point.PeriodStart), Volume.Grouping, CoveredDays));

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        var bands = Statistics.PostPerformance.ViewsDistribution;
        MarkMedianColumn(
            ViewsDistributionOptions,
            [.. bands.Select(ViewsRangeLabel)],
            Statistics.PostPerformance.MedianViews is { } median ? BucketIndex.OfViews(median, bands) : null,
            MedianViewsValue);
    }

    protected readonly ApexChartOptions<ChartPoint> ViewsDistributionOptions = UseLabelsAboveColumns(
        CreateChartOptions<ChartPoint>(colors: [UserColorsPalette.Primary], yAxisTitle: "Posts", xAxisTitle: "Views per post"));
}
