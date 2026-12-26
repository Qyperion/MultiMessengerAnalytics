using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Models;

public enum StreakBandKind
{
    Streak,
    Silence,
}

/// <param name="Index">The band's place in its list, longest first.</param>
public readonly record struct StreakTimelineBand(StreakBandKind Kind, int Index);

/// <param name="Months">Messages per calendar month, oldest first.</param>
/// <param name="Streaks">Longest first, in days of the day boundary; <paramref name="Silences"/> likewise.</param>
public sealed record StreakTimelineModel(
    IReadOnlyList<ActivityPoint> Months, IReadOnlyList<TimePeriod> Streaks, IReadOnlyList<TimePeriod> Silences)
{
    public bool HasMessages => Months.Count > 0;

    public DateTime From => Months[0].PeriodStart;

    public DateTime To => Months[^1].PeriodStart.AddMonths(1);

    public double Days => (To - From).TotalDays;

    /// <param name="visibleDays">How many days of the axis the chart shows; the whole timeline when not zoomed.</param>
    public StreakTimelineLayout LayoutFor(double? visibleDays = null)
    {
        var window = visibleDays ?? Days;
        return new StreakTimelineLayout(Draw(Streaks, window), Draw(Silences, window));
    }

    // Streak labels and silence labels stand at different heights, so each list is laid out on its own.
    private static DrawnStreakBand[] Draw(IReadOnlyList<TimePeriod> bands, double visibleDays)
    {
        var narrowestDays = StreakTimelineLayout.NarrowestBandDays(visibleDays);
        var drawn = bands
            .Select(band =>
            {
                var from = band.StartOfPeriod.Date;
                return new DrawnStreakBand(
                    from, from.AddDays(Math.Max(band.PeriodDuration, narrowestDays)), $"{NumberFormat.Integer(band.PeriodDuration)} d", LabelRow: 0);
            })
            .ToArray();
        return StreakTimelineLayout.SpreadLabels(drawn, visibleDays);
    }

    /// <summary>The month's tooltip names every band that takes in any of its days, so a band whose label is hidden
    /// still says its length.</summary>
    public IReadOnlyList<string> BandLinesIn(DateTime monthStart)
    {
        var monthEnd = monthStart.AddMonths(1);
        return
        [
            .. Lines(Streaks, "Streak"),
            .. Lines(Silences, "Silence"),
        ];

        IEnumerable<string> Lines(IReadOnlyList<TimePeriod> bands, string kind) => bands
            .Where(band => band.StartOfPeriod.Date < monthEnd && band.StartOfPeriod.Date.AddDays(band.PeriodDuration) > monthStart)
            .OrderBy(band => band.StartOfPeriod)
            .Select(band => $"{kind} of {NumberFormat.Quantity(band.PeriodDuration, "day")}");
    }
}

/// <param name="From">The band's first day.</param>
/// <param name="To">The day after its last, later when the band is widened to the narrowest drawable band.</param>
/// <param name="LabelRow">0 next to the band; 1 a row further out, where the label would run into a neighbour's; null
/// where both rows would, so the label is hidden.</param>
public readonly record struct DrawnStreakBand(DateTime From, DateTime To, string Label, int? LabelRow);

/// <summary>The bands as drawn on the axis window they were laid out for, in the model's order.</summary>
public sealed record StreakTimelineLayout(IReadOnlyList<DrawnStreakBand> Streaks, IReadOnlyList<DrawnStreakBand> Silences)
{
    // A band narrower than this share of the visible axis would be a hairline nobody can see or click.
    private const int NarrowestBandsPerWindow = 300;

    // The plot is 1473 px wide at 1920×1080, the narrowest supported screen; on a wider one the labels only get more
    // room. A label's width is estimated from its length: about 6.5 px a character at the 11 px band label font.
    private const double NarrowestPlotWidthPx = 1473;
    private const double LabelCharWidthPx = 6.5;
    private const double LabelGapPx = 4;

    internal static int NarrowestBandDays(double visibleDays) =>
        Math.Max(1, (int)Math.Ceiling(visibleDays / NarrowestBandsPerWindow));

    // From left to right a label takes the first row where it clears the previous label by the gap, else the second;
    // when neither is free it is hidden, and the band's length is left to its months' tooltip.
    internal static DrawnStreakBand[] SpreadLabels(DrawnStreakBand[] bands, double visibleDays)
    {
        var daysPerPx = visibleDays / NarrowestPlotWidthPx;
        double[] rowRight = [double.NegativeInfinity, double.NegativeInfinity];
        foreach (var index in Enumerable.Range(0, bands.Length).OrderBy(index => LabelLeft(bands[index])))
        {
            var left = LabelLeft(bands[index]);
            int? row = left >= rowRight[0] + LabelGapPx * daysPerPx ? 0
                : left >= rowRight[1] + LabelGapPx * daysPerPx ? 1
                : null;
            if (row is { } free)
                rowRight[free] = left + LabelWidthDays(bands[index]);
            bands[index] = bands[index] with { LabelRow = row };
        }

        return bands;

        double LabelLeft(DrawnStreakBand band) =>
            (band.From - DateTime.MinValue).TotalDays + ((band.To - band.From).TotalDays - LabelWidthDays(band)) / 2;

        double LabelWidthDays(DrawnStreakBand band) => band.Label.Length * LabelCharWidthPx * daysPerPx;
    }

    public bool DrawsLike(StreakTimelineLayout other) =>
        Streaks.SequenceEqual(other.Streaks) && Silences.SequenceEqual(other.Silences);

    /// <summary>A streak before a silence: where a widened streak runs over its neighbour, it is drawn on top.</summary>
    public StreakTimelineBand? BandAt(DateTime moment) =>
        IndexAt(Streaks, moment) is { } streak ? new StreakTimelineBand(StreakBandKind.Streak, streak)
        : IndexAt(Silences, moment) is { } silence ? new StreakTimelineBand(StreakBandKind.Silence, silence)
        : null;

    private static int? IndexAt(IReadOnlyList<DrawnStreakBand> bands, DateTime moment)
    {
        for (int i = 0; i < bands.Count; i++)
        {
            if (moment >= bands[i].From && moment < bands[i].To)
                return i;
        }

        return null;
    }
}
