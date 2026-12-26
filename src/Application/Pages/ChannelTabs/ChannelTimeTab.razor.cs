using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelTimeTabComponent : ChannelTabBase
{
    private PostTimingStatistics Timing => Statistics.PostTiming;

    // Blazor-ApexCharts draws a series once, so the points and their options last as long as the analysis.
    protected IReadOnlyList<PostTimingPoint> ByHour => GetOrCompute(nameof(ByHour), () => (IReadOnlyList<PostTimingPoint>)
        [.. Timing.ByHour.Select(hour => new PostTimingPoint(
            ClockFormat.HourOfDay(hour.Hour), hour.PostCount, hour.AveragedPostCount, WholeViews(hour.MeanViews)))]);

    protected IReadOnlyList<PostTimingPoint> ByWeekday => GetOrCompute(nameof(ByWeekday), () => (IReadOnlyList<PostTimingPoint>)
    [
        .. Timing.ByWeekday
            .OrderBy(day => WeekdayLabel.Position(day.Weekday))
            .Select(day => new PostTimingPoint(
                WeekdayLabel.Full(day.Weekday), day.PostCount, day.AveragedPostCount, WholeViews(day.MeanViews))),
    ]);

    protected ApexChartOptions<PostTimingPoint> ByHourOptions => GetOrCompute(nameof(ByHourOptions), () => TimingOptions("Hour", ByHour));
    protected ApexChartOptions<PostTimingPoint> ByWeekdayOptions => GetOrCompute(nameof(ByWeekdayOptions), () => TimingOptions("Weekday", ByWeekday));

    private ApexChartOptions<PostTimingPoint> TimingOptions(string xAxisTitle, IReadOnlyList<PostTimingPoint> points) =>
        HasPostCounters ? CreatePostTimingOptions(xAxisTitle, points) : CreatePostsOnlyOptions(xAxisTitle);

    // The tooltip would show two decimals, and a fraction of a view says nothing.
    private static decimal? WholeViews(double? meanViews) =>
        meanViews is { } views ? RoundChartValue(views, 0, MidpointRounding.AwayFromZero) : null;

    protected const int LowVolumePostsThreshold = StatisticsDisplayConstants.PostTiming.LowVolumePostsThreshold;

    protected bool HasLowVolumePoints => ByHour.Concat(ByWeekday).Any(point => point.IsLowVolume);

    // Taller than ChartHeights.Half: where the source tells views, each chart of the pair carries a second value axis and
    // a legend of its two series.
    protected const int PostTimingChartHeightPx = 340;

    protected string PostingScheduleTitle => HasPostCounters ? "Posting schedule and average views" : "Posting schedule";

    protected string PostingScheduleNote => string.Join(" ", PostingScheduleSentences());

    private IEnumerable<string> PostingScheduleSentences()
    {
        if (!HasPostCounters)
        {
            yield return "The posts published in each hour and on each weekday.";
            yield break;
        }

        yield return "Bars: the posts published in each hour and on each weekday. Line: the average views of those posts.";
        yield return "Correlation, not causation: views keep adding up for days, so the hour a post went out is associated with reach without causing it.";
        if (HasLowVolumePoints)
            yield return $"Rings: hours and weekdays with fewer than {LowVolumePostsThreshold} posts, an album counted once — an average there rests on a handful of posts.";
    }

    protected const string PostsSeriesName = "Posts";
    protected const string MeanViewsSeriesName = "Average views";

    private static ApexChartOptions<PostTimingPoint> CreatePostTimingOptions(string xAxisTitle, IReadOnlyList<PostTimingPoint> points)
    {
        var options = CreateColumnsWithLineOptions<PostTimingPoint>(
            columnColor: PostTimingPalette.Posts,
            lineColor: PostTimingPalette.MeanViews,
            columnAxisTitle: PostsSeriesName,
            lineAxisTitle: MeanViewsSeriesName,
            xAxisTitle: xAxisTitle);
        // From zero like the bars beside it: an axis cut to the range of the averages would overstate their spread.
        options.Yaxis[1].Min = 0;
        UseHollowLineMarkers(
            options,
            points.Index().Where(point => point.Item.IsLowVolume).Select(point => point.Index),
            PostTimingPalette.MeanViews);
        return options;
    }

    private static ApexChartOptions<PostTimingPoint> CreatePostsOnlyOptions(string xAxisTitle) =>
        CreateChartOptions<PostTimingPoint>(colors: [UserColorsPalette.Primary], yAxisTitle: PostsSeriesName, xAxisTitle: xAxisTitle);

    protected IReadOnlyList<ChartPoint> GapDistributionSeries => MinuteBucketLabels.Points(Timing.GapDistribution);

    protected bool HasCadence => Timing.GapDistribution.Count > 0;

    protected string MedianGapValue => Timing.MedianGap is { } gap ? DurationFormat.FromSeconds(gap.TotalSeconds) : Placeholder.Missing;
    protected string MeanGapValue => Timing.MeanGap is { } gap ? DurationFormat.FromSeconds(gap.TotalSeconds) : Placeholder.Missing;

    protected string LongestSilenceValue => Timing.LongestSilence is { } silence
        ? DurationFormat.FromSeconds(silence.Duration.TotalSeconds)
        : Placeholder.Missing;

    protected string LongestSilenceCaption => Timing.LongestSilence is { } silence
        ? PeriodLabel.DayRange(silence.Start, silence.End, Statistics.Configuration.DayBoundary)
        : string.Empty;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        MarkMedianColumn(
            GapOptions,
            MinuteBucketLabels.Of(Timing.GapDistribution),
            Timing.MedianGap is { } median ? BucketIndex.OfMinutes(median.TotalMinutes, StatisticsConstants.Channel.PostGapBuckets) : null,
            MedianGapValue);
    }

    protected readonly ApexChartOptions<ChartPoint> GapOptions = UseLabelsAboveColumns(
        CreateChartOptions<ChartPoint>(colors: [UserColorsPalette.Primary], yAxisTitle: "Gaps", xAxisTitle: "Gap between posts"));

    /// <param name="AveragedPostCount">An album once, while <paramref name="PostCount"/> counts each photo or video in it.</param>
    /// <param name="MeanViews">Null where no post there carries a view count: the line breaks instead of dropping to zero.</param>
    public sealed record PostTimingPoint(string Label, int PostCount, int AveragedPostCount, decimal? MeanViews)
    {
        public bool IsLowVolume => MeanViews is not null && AveragedPostCount < LowVolumePostsThreshold;
    }
}
