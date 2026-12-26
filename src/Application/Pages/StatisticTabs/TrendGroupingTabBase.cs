using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public abstract class TrendGroupingTabBase : StatisticsTabBase
{
    /// <summary>Until the step is switched, the one the chat's volume suits.</summary>
    protected TrendPeriodGrouping SelectedGrouping
    {
        get => CardView(StartingGrouping);
        set => KeepCardView(value);
    }

    private TrendPeriodGrouping StartingGrouping =>
        GetOrCompute(nameof(StartingGrouping), () => TrendViz.StartingGrouping(Trends.Summaries));

    protected ActivityChartGrouping ChartGrouping => ToActivityGrouping(SelectedGrouping);

    protected string PeriodNoun => SelectedGrouping.ToString().ToLowerInvariant();

    protected string LabelOf(DateTime periodStart) => PeriodLabel.Format(periodStart, SelectedGrouping);

    protected PartialPeriodMarks PartialPeriodsOf(IEnumerable<DateTime> periodStarts) =>
        PartialPeriodMarks.Of(periodStarts, SelectedGrouping, CoveredDays);

    protected ApexChartOptions<TrendChartPoint> WithPeriodLabels(ApexChartOptions<TrendChartPoint> options, int pointCount)
    {
        UseSparsePeriodLabels(options, pointCount, SelectedGrouping);
        return options;
    }

    /// <summary>The tab's line and area charts over one period axis.</summary>
    protected string LineCursorGroup { get; } = NewCursorGroup();

    /// <summary>The tab's column charts over the same axis.</summary>
    protected string ColumnCursorGroup { get; } = NewCursorGroup();

    protected ApexChartOptions<TrendChartPoint> WithLineCursor(ApexChartOptions<TrendChartPoint> options) =>
        ShareCursor(options, LineCursorGroup);

    protected ApexChartOptions<TrendChartPoint> WithColumnCursor(ApexChartOptions<TrendChartPoint> options) =>
        ShareCursor(options, ColumnCursorGroup);

    protected static ApexChartOptions<TrendChartPoint> FadeLowVolume(ApexChartOptions<TrendChartPoint> options, IReadOnlyList<PeriodVolume> periods)
    {
        FadeLowVolumePeriods(options, periods, StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold);
        AlignWithVolumeStrip(options);
        return options;
    }

    /// <summary>The top of the value axis when a faded period would set it: the periods of enough messages decide, so a
    /// handful of messages cannot squash them. Null when no faded period rises above them.</summary>
    /// <param name="series">Each runs over <paramref name="periods"/>.</param>
    protected static RoundValueAxis? FullPeriodsAxisCap(IReadOnlyList<PeriodVolume> periods, IReadOnlyList<IReadOnlyList<TrendChartPoint>> series) =>
        ValueAxisMath.FullPeriodsAxisCap(
            PlottedValuesOf(periods, series).Select(value => (value.Value, IsFaded(periods[value.Period]))));

    /// <summary>Ends the axis at <see cref="FullPeriodsAxisCap"/> and marks a faded period above it with its highest value;
    /// without a cap the axis fits every value. Call after <see cref="MarkPartialPeriods"/>, as
    /// <see cref="CapValueAxis"/> asks.</summary>
    protected static ApexChartOptions<TrendChartPoint> FitValueAxisToFullPeriods(
        ApexChartOptions<TrendChartPoint> options, IReadOnlyList<PeriodVolume> periods,
        IReadOnlyList<IReadOnlyList<TrendChartPoint>> series, Func<double, string> valueText)
    {
        var values = PlottedValuesOf(periods, series).ToList();
        if (FullPeriodsAxisCap(periods, series) is not { } cap)
            return UseRoundFractionalAxis(options, values.Select(value => value.Value));

        CapValueAxis(options, cap, values
            .Where(value => value.Value > cap.Max)
            .GroupBy(value => value.Period)
            .Select(period => (periods[period.Key].Label, period.Max(value => value.Value))), valueText);
        return options;
    }

    protected static string FullPeriodsAxisNote(string axisTop) =>
        $"The axis ends at {axisTop}, which fits every period of {NumberFormat.Integer(StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold)}+ " +
        "messages; ▲ marks a faded period above it with its value.";

    private static bool IsFaded(PeriodVolume period) => period.Messages < StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold;

    private static IEnumerable<(int Period, double Value)> PlottedValuesOf(
        IReadOnlyList<PeriodVolume> periods, IReadOnlyList<IReadOnlyList<TrendChartPoint>> series)
    {
        for (int period = 0; period < periods.Count; period++)
            foreach (var points in series)
                if (period < points.Count && points[period].Value is { } value)
                    yield return (period, (double)value);
    }
}
