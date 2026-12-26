using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>Not offered when the source tells neither replies nor reactions.</summary>
public class InfluenceTrendsTabComponent : TrendGroupingTabBase, IGroupOnlyTab
{
    protected string ChartCaption => ReceivedEngagement.DrawnMembersCaption(leavesMembersOut: RankedSeries.Count > DrawnSeries.Count);

    protected string NoEngagementOverTimeText => ReceivedEngagement.NoneOverTimeText;

    protected string NoEngagementText => ReceivedEngagement.NoMemberReceivedText;

    protected string BreakdownCaption =>
        $"Ranked by total received engagement {ShownPeriod.InPeriodOr("across the whole history")}. Best period is the "
        + "member's strongest single period at the current granularity"
        + (EngagementBreakdown.HasOthers ? "; per-member, so the folded Others row shows —." : ".");

    protected bool HasData =>
        Statistics.Influence.TotalReceivedReplies + Statistics.Influence.TotalReceivedReactions > 0;

    private IReadOnlyList<InfluenceTrendSeries> CurrentSeries => GetOrCompute($"{nameof(CurrentSeries)}:{SelectedGrouping}", () =>
        (IReadOnlyList<InfluenceTrendSeries>)
        [
            .. Statistics.InfluenceTimeline.PointsByGrouping[SelectedGrouping]
                .Select(series => series with { Points = ShownPeriod.StepsOf(series.Points, point => point.PeriodStart) }),
        ]);

    private IReadOnlyList<InfluenceTrendSeries> RankedSeries =>
        GetOrCompute($"{nameof(RankedSeries)}:{SelectedGrouping}", () =>
            (IReadOnlyList<InfluenceTrendSeries>)CurrentSeries
                .Select(series => (Series: series, Total: TotalEngagement(series)))
                .Where(entry => entry.Total > 0)
                .OrderByDescending(entry => entry.Total)
                .ThenBy(entry => entry.Series.UserId, StringComparer.Ordinal)
                .Select(entry => entry.Series)
                .ToList());

    // The tail is dropped, as the caption says, not folded onto an aggregate series.
    private IReadOnlyList<InfluenceTrendSeries> DrawnSeries =>
        GetOrCompute($"{nameof(DrawnSeries)}:{SelectedGrouping}", () => (IReadOnlyList<InfluenceTrendSeries>)[.. RankedSeries.Take(TopK)]);

    protected IReadOnlyList<NamedTrendSeries> EngagementSeries =>
        GetOrCompute($"{nameof(EngagementSeries)}:{SelectedGrouping}", () =>
        {
            var colors = UserColorsPalette.ShownMemberColors(GetUserColorMap(), [.. DrawnSeries.Select(series => (string?)series.UserId)]);
            return (IReadOnlyList<NamedTrendSeries>)DrawnSeries
                .Select((series, index) => new NamedTrendSeries(
                    MemberDisplayName.Of(series.Name, series.UserId),
                    colors[index],
                    series.Points.Select(point => new TrendChartPoint(LabelOf(point.PeriodStart), point.ReceivedEngagement)).ToList()))
                .ToList();
        });

    protected ApexChartOptions<TrendChartPoint> EngagementChartOptions =>
        GetOrCompute($"{nameof(EngagementChartOptions)}:{SelectedGrouping}", () =>
        {
            var options = CreateChartOptions<TrendChartPoint>(
                yAxisTitle: "Received engagement", xAxisTitle: "Period");
            options.Colors = EngagementSeries.Select(series => series.Color).ToList();
            WithPeriodLabels(options, EngagementSeries.FirstOrDefault()?.Points.Count ?? 0);
            MarkPartialPeriods(options, EngagementPartialPeriods);
            return StartValueAxisAtZero(TrendViz.ApplyPrecision(options, 0));
        });

    protected PartialPeriodMarks EngagementPartialPeriods => GetOrCompute($"{nameof(EngagementPartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodsOf(RankedSeries.FirstOrDefault()?.Points.Select(point => point.PeriodStart) ?? []));

    private EngagementMovers Movers =>
        GetOrCompute($"{nameof(Movers)}:{SelectedGrouping}", () => EngagementMovers.Of(CurrentSeries, SelectedGrouping, CoveredDays));

    protected EngagementMover? Rising => Movers.Rising;

    protected EngagementMover? Cooling => Movers.Cooling;

    protected bool HasMovers => Rising is not null || Cooling is not null;

    protected GroupBreakdown EngagementBreakdown => BuildBreakdown(
        $"{nameof(EngagementBreakdown)}:{SelectedGrouping}",
        rankMetric: user => SeriesOf(user) is { } series ? TotalEngagement(series) : 0,
        columns: [new("Best period", members => members.Count == 1 ? BestPeriodOf(members[0]) : Placeholder.Missing)]);

    private IReadOnlyDictionary<string, InfluenceTrendSeries> SeriesByUserId =>
        GetOrCompute($"{nameof(SeriesByUserId)}:{SelectedGrouping}", () =>
            (IReadOnlyDictionary<string, InfluenceTrendSeries>)CurrentSeries
                .ToDictionary(series => series.UserId, StringComparer.Ordinal));

    private InfluenceTrendSeries? SeriesOf(UserMessagesStatistics user) =>
        SeriesByUserId.GetValueOrDefault(ResolveMemberId(user));

    // The whole period's, as Influence → Ranking counts it: the axis leaves out a step without a day of the period.
    private int TotalEngagement(InfluenceTrendSeries series) =>
        Statistics.Influence.ResultByUserId.GetValueOrDefault(series.UserId)?.ReceivedEngagement ?? 0;

    private string BestPeriodOf(UserMessagesStatistics user)
    {
        var best = SeriesOf(user)?.Points
            .Where(point => point.ReceivedEngagement > 0)
            .OrderByDescending(point => point.ReceivedEngagement)
            .ThenBy(point => point.PeriodStart)
            .FirstOrDefault();
        return best is null ? Placeholder.Missing : LabelOf(best.PeriodStart);
    }

    protected string MoverCaption(EngagementMover mover) =>
        $"{NumberFormat.SignedInteger(mover.Delta)} engagement · {LabelOf(mover.PreviousStart)} → {LabelOf(mover.LatestStart)}";
}
