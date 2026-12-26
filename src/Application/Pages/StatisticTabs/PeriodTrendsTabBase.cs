using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public abstract class PeriodTrendsTabBase : TrendGroupingTabBase
{
    /// <summary>False for a closed period with messages only past midnight of its last day: they fall in no month or year
    /// of it.</summary>
    protected bool HasData => Trends.Summaries[SelectedGrouping].Any(series => series.Points.Count > 0);

    /// <param name="periods">A period with no values, null, leaves a gap in every series.</param>
    protected IReadOnlyList<NamedTrendSeries> BuildMemberSeries<TValue>(
        IEnumerable<(DateTime PeriodStart, IReadOnlyDictionary<string, TValue>? ValueByUserId)> periods,
        Func<IEnumerable<TValue>, decimal> fold)
        where TValue : struct
    {
        var list = periods.ToList();
        var colors = SeriesColors;

        List<NamedTrendSeries> series =
            [.. SeriesMembers.Select((member, index) => SeriesOf(ResolveMemberName(member), colors[index], [ResolveMemberId(member)]))];
        if (SeriesTailIds is { Count: > 0 } tailIds)
            series.Add(SeriesOf(GroupPresentationContext.OthersLabel(tailIds.Count), colors[^1], tailIds));

        return series;

        NamedTrendSeries SeriesOf(string name, string color, IReadOnlyList<string> userIds) => new(name, color,
        [
            .. list.Select(period => new TrendChartPoint(
                LabelOf(period.PeriodStart),
                period.ValueByUserId is { } values ? fold(userIds.Select(id => values.GetValueOrDefault(id))) : null)),
        ]);
    }

    protected ApexChartOptions<TrendChartPoint> StackedOptions(
        IReadOnlyList<NamedTrendSeries> series, string yAxisTitle, bool max100, PartialPeriodMarks partialPeriods)
    {
        var options = CreateChartOptions<TrendChartPoint>(yAxisTitle: yAxisTitle, xAxisTitle: "Period", stacked: true);
        options.Colors = [.. series.Select(item => item.Color)];
        if (max100)
            UseHundredPercentAxis(options);
        MarkPartialPeriods(options, partialPeriods);
        return TrendViz.ApplyPrecision(WithPeriodLabels(options, series.FirstOrDefault()?.Points.Count ?? 0), 1, percent: max100);
    }

    protected static ApexChartOptions<TrendChartPoint> WithIsolatedPointMarkers(
        ApexChartOptions<TrendChartPoint> options, IEnumerable<TrendChartPoint> points, string color)
    {
        MarkIsolatedPoints(options, points.Select(point => point.Value), color);
        return options;
    }
}
