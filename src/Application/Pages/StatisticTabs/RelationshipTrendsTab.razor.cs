using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class RelationshipTrendsTabComponent : PeriodTrendsTabBase
{
    protected IReadOnlyList<NamedTrendSeries> BalanceShareSeries => GetOrCompute($"{nameof(BalanceShareSeries)}:{SelectedGrouping}", () =>
        BuildUserShareSeries(Trends.Balance[SelectedGrouping].Select(period => (period.PeriodStart, period.TotalMessages, period.SharePercentByUserId))));

    protected IReadOnlyList<TrendChartPoint> BalanceScorePoints => GetOrCompute($"{nameof(BalanceScorePoints)}:{SelectedGrouping}", () =>
        Trends.Balance[SelectedGrouping]
            .Select(period => new TrendChartPoint(LabelOf(period.PeriodStart), TrendViz.Round(period.BalanceScore * 100, 1)))
            .ToList());

    protected ApexChartOptions<TrendChartPoint> BalanceShareOptions => GetOrCompute($"{nameof(BalanceShareOptions)}:{SelectedGrouping}", () =>
    {
        var options = StackedOptions(BalanceShareSeries, "Share %", max100: true, BalancePartialPeriods);
        // ApexCharts fills an area with a fading gradient by default: stacked, the bands blend and match no legend color.
        options.Fill = new Fill { Type = FillType.Solid, Opacity = 1 };
        MarkIsolatedStackPeriods(options, TrendViz.StackBands(BalanceShareSeries.Select(series => (series.Points, series.Color))));
        return WithLineCursor(FadeLowVolume(options, BalancePeriods));
    });

    protected IReadOnlyList<PeriodVolume> BalancePeriods => GetOrCompute($"{nameof(BalancePeriods)}:{SelectedGrouping}", () =>
        (IReadOnlyList<PeriodVolume>)Trends.Balance[SelectedGrouping]
            .Select(period => new PeriodVolume(LabelOf(period.PeriodStart), period.TotalMessages))
            .ToList());

    protected PartialPeriodMarks BalancePartialPeriods => GetOrCompute($"{nameof(BalancePartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodsOf(Trends.Balance[SelectedGrouping].Select(period => period.PeriodStart)));

    protected ApexChartOptions<TrendChartPoint> BalanceScoreOptions =>
        GetOrCompute($"{nameof(BalanceScoreOptions)}:{SelectedGrouping}", () => WithLineCursor(MarkPartialPeriods(
            WithIsolatedPointMarkers(
                FadeLowVolume(WithPeriodLabels(BuildBalanceScoreOptions(), Trends.Balance[SelectedGrouping].Count), BalancePeriods),
                BalanceScorePoints,
                SeriesColorsPalette.WholeConversation),
            BalancePartialPeriods)));

    protected string BalanceScoreTitle => IsGroup ? "Contribution evenness" : "Balance score";

    protected string BalanceScoreSeriesName => IsGroup ? "Evenness" : "Balance";

    protected string BalanceNote => IsGroup
        ? "Each member's share of messages per period, plus contribution evenness (100% = perfectly even, 0% = one member sends everything)."
        : "Each participant's share of messages per period, plus a balance score (100% = perfectly even, 0% = one person sends everything).";

    protected bool HasInitiative => Trends.Initiative[SelectedGrouping].Count > 0;

    protected IReadOnlyList<NamedTrendSeries> InitiativeShareSeries => GetOrCompute($"{nameof(InitiativeShareSeries)}:{SelectedGrouping}", () =>
        BuildUserShareSeries(Trends.Initiative[SelectedGrouping].Select(period => (period.PeriodStart, period.Total, period.SharePercentByUserId))));

    protected ApexChartOptions<TrendChartPoint> InitiativeShareOptions => GetOrCompute($"{nameof(InitiativeShareOptions)}:{SelectedGrouping}", () =>
        StackedOptions(InitiativeShareSeries, "Share %", max100: true, InitiativePartialPeriods));

    protected PartialPeriodMarks InitiativePartialPeriods => GetOrCompute($"{nameof(InitiativePartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodsOf(Trends.Initiative[SelectedGrouping].Select(period => period.PeriodStart)));

    /// <summary>Always monthly. A group's members go busiest first; a private chat keeps the owner on top.</summary>
    protected IReadOnlyList<ThemeRiverSeries> RiverSeries => GetOrCompute(nameof(RiverSeries), () =>
    {
        var bands = new List<ThemeRiverSeries>();
        foreach (var series in Trends.Summaries[TrendPeriodGrouping.Month])
        {
            if (series.UserId is { } userId && series.Points.Any(point => point.MessagesCount > 0))
                bands.Add(new ThemeRiverSeries(
                    userId, series.Points.ToDictionary(point => DateOnly.FromDateTime(point.PeriodStart), point => point.MessagesCount)));
        }
        return (IReadOnlyList<ThemeRiverSeries>)(IsGroup ? [.. bands.OrderByDescending(band => band.MonthlyCounts.Values.Sum())] : bands);
    });

    /// <summary>The two of a private chat face each other across the axis; the members of a group stack up, two as well.</summary>
    protected bool MirrorsRiver => !IsGroup && RiverSeries.Count == 2;

    protected string RiverTitle => MirrorsRiver ? "Messages per month, mirrored" : IsGroup ? "Messages per month by member" : "Messages per month";

    protected string RiverReading => MirrorsRiver && RiverSeries is [var above, var below]
        ? $"Reading: {ResolveUserName(above.EntityId)}'s messages each month rise above the axis, {ResolveUserName(below.EntityId)}'s " +
          "fall below it; the further a band reaches, the more messages that month."
        : IsGroup
            ? "Reading: each member's monthly messages stack on top of the members below; the thicker a band, the more " +
              "messages that member wrote that month."
            : "Reading: the thicker the band, the more messages that month.";

    /// <summary>A period with nothing to share out is a gap: shares of 0% would pull every line down to the axis.</summary>
    private IReadOnlyList<NamedTrendSeries> BuildUserShareSeries(
        IEnumerable<(DateTime PeriodStart, int Total, IReadOnlyDictionary<string, double> Shares)> periods) =>
        BuildMemberSeries(
            periods.Select(period => (period.PeriodStart, period.Total > 0 ? period.Shares : null)),
            shares => RoundChartValue(shares.Sum(), 1));

    private ApexChartOptions<TrendChartPoint> BuildBalanceScoreOptions()
    {
        var options = CreateChartOptions<TrendChartPoint>(colors: [SeriesColorsPalette.WholeConversation], yAxisTitle: $"{BalanceScoreTitle} %", xAxisTitle: "Period");
        return TrendViz.ApplyPrecision(UseHundredPercentAxis(options, fromZero: true), 1, percent: true);
    }
}
