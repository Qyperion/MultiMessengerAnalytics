using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="FirstDay">Orders the rows: the earliest comer on top.</param>
/// <param name="Counts">Messages per period, one for each period of the shared axis.</param>
public sealed record ActivityStripSource(string Name, DateTime FirstDay, IReadOnlyList<int> Counts);

public sealed record ActivityStripCell(string Period, int Count);

public sealed record ActivityStripRow(string Name, IReadOnlyList<ActivityStripCell> Cells);

/// <param name="To">Inclusive.</param>
public sealed record ActivityStripRange(int From, int To, string Label, string Color);

/// <summary>A row per member or chat and a cell per period, colored by the range its message count falls in. The
/// ranges are shared by every row and widen by about the same factor each, so the busiest row does not wash out
/// the rest.</summary>
/// <param name="AxisLabels">Per period: the year where one begins, otherwise empty.</param>
public sealed record ActivityStrips(
    ActivityChartGrouping Grouping,
    IReadOnlyList<string> Periods,
    IReadOnlyList<string> AxisLabels,
    IReadOnlyList<ActivityStripRow> Rows,
    IReadOnlyList<ActivityStripRange> Ranges)
{
    /// <summary>About six pixels a cell on the plot at 1920×1080; a longer history is drawn by quarter.</summary>
    public const int MaxMonthColumns = 240;

    /// <summary>Fewer periods leave nothing to compare along a row.</summary>
    public const int MinPeriods = 3;

    public const int MaxRanges = 5;

    public bool HasEnoughPeriods => Rows.Count > 0 && Periods.Count >= MinPeriods;

    public static ActivityChartGrouping GroupingFor(int monthCount) =>
        monthCount > MaxMonthColumns ? ActivityChartGrouping.Quarter : ActivityChartGrouping.Month;

    /// <summary>Rows that start on the same day keep the order they came in.</summary>
    /// <param name="periodStarts">Consecutive months or quarters, oldest first.</param>
    public static ActivityStrips Of(
        ActivityChartGrouping grouping, IReadOnlyList<DateTime> periodStarts, IEnumerable<ActivityStripSource> rows)
    {
        var periods = periodStarts.Select(start => PeriodLabel.Format(start, grouping)).ToList();
        var ordered = rows.OrderBy(row => row.FirstDay).ToList();
        int busiestCell = ordered.SelectMany(row => row.Counts).DefaultIfEmpty(0).Max();

        return new ActivityStrips(
            grouping,
            periods,
            YearLabels(grouping, periodStarts),
            [
                .. ordered.Select(row => new ActivityStripRow(
                    row.Name, [.. periods.Select((period, index) => new ActivityStripCell(period, row.Counts[index]))])),
            ],
            RangesFor(busiestCell));
    }

    /// <summary>Up to <see cref="MaxRanges"/> ranges from 1 to <paramref name="busiestCell"/>, each starting at a
    /// round number — 1, 2 or 5 times a power of ten — nearest to an even split of the scale by ratio.</summary>
    public static IReadOnlyList<ActivityStripRange> RangesFor(int busiestCell)
    {
        if (busiestCell < 1)
            return [];

        var starts = new List<int> { 1 };
        for (int step = 1; step < MaxRanges; step++)
        {
            int start = NearestRoundNumber(Math.Pow(busiestCell, (double)step / MaxRanges));
            if (start > starts[^1] && start <= busiestCell)
                starts.Add(start);
        }

        return
        [
            .. starts.Select((start, index) =>
            {
                bool isLast = index == starts.Count - 1;
                int end = isLast ? busiestCell : starts[index + 1] - 1;
                return new ActivityStripRange(start, end, RangeLabel(start, end, isLast), ShadeOf(index, starts.Count));
            }),
        ];
    }

    private static string RangeLabel(int start, int end, bool isLast) => (isLast, start == end) switch
    {
        (_, true) => NumberFormat.Integer(start),
        (true, _) => $"{NumberFormat.Integer(start)}+",
        _ => $"{NumberFormat.Integer(start)}–{NumberFormat.Integer(end)}",
    };

    // The palest and the darkest shade stay the ends of a scale shorter than the palette.
    private static string ShadeOf(int index, int rangeCount)
    {
        var scale = HeatmapPalette.ScaleOnBlank;
        return rangeCount == 1
            ? scale[scale.Count / 2]
            : scale[(int)Math.Round((double)index * (scale.Count - 1) / (rangeCount - 1), MidpointRounding.ToEven)];
    }

    private static readonly int[] RoundLeadingDigits = [1, 2, 5, 10];

    private static int NearestRoundNumber(double value)
    {
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        return (int)RoundLeadingDigits
            .Select(digit => digit * magnitude)
            .MinBy(candidate => Math.Abs(Math.Log(candidate / value)));
    }

    private const int QuartersBeforeNextYear = 2;

    private static IReadOnlyList<string> YearLabels(ActivityChartGrouping grouping, IReadOnlyList<DateTime> periodStarts)
    {
        if (grouping == ActivityChartGrouping.Month)
            return MonthAxisYearLabels.Of([.. periodStarts.Select(DateOnly.FromDateTime)]);

        // A history that begins in a year's last quarter leaves that year unnamed, as a month axis does.
        return
        [
            .. periodStarts.Select((start, index) =>
                start.Month == 1 || (index == 0 && QuartersLeftInYear(start) >= Math.Min(QuartersBeforeNextYear, periodStarts.Count))
                    ? start.Year.ToString(CultureInfo.InvariantCulture)
                    : string.Empty),
        ];
    }

    private static int QuartersLeftInYear(DateTime quarterStart) => (12 - quarterStart.Month) / 3 + 1;
}
