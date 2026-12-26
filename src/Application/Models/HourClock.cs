using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Shares">Percents of the series' own messages, one per clock hour from 00 to 23.</param>
/// <param name="Messages">The messages behind each share, for the tooltip; null where the chart names none.</param>
public sealed record HourClockSeries(
    string Name, string Color, IReadOnlyList<double> Shares, bool Emphasized = false, IReadOnlyList<int>? Messages = null);

/// <summary>A day drawn as a circle: bars stand side by side in every hour, lines run over them as closed loops.</summary>
public sealed record HourClock(IReadOnlyList<HourClockSeries> Bars, IReadOnlyList<HourClockSeries> Lines)
{
    public const int Hours = 24;

    // Every ring keeps its label along the radius even on the smallest clock, the 320 px one of a member profile.
    private const int MaxRings = 3;

    private static readonly double[] RingSteps = [0.5, 1, 2, 2.5, 4, 5, 10, 20, 25, 50];

    public double Peak { get; } = Bars.Concat(Lines).SelectMany(series => series.Shares).DefaultIfEmpty().Max();

    public bool HasMessages => Peak > 0;

    /// <summary>The distance between two rings, in percent: the step whose outer ring reaches past the peak most
    /// tightly in at most three rings; of two equally tight, the one with more rings.</summary>
    public double RingStep => RingSteps
        .Where(step => RingsFor(step) <= MaxRings)
        .OrderBy(step => RingsFor(step) * step)
        .ThenBy(step => step)
        .FirstOrDefault(RingSteps[^1]);

    public double RingMax => RingsFor(RingStep) * RingStep;

    private double RingsFor(double step) => Math.Max(1, Math.Ceiling(Peak / step));

    /// <summary>The hour whose start has the least activity on both sides: the ring labels stand there, off the
    /// bars and lines.</summary>
    public int QuietestHourStart { get; } = Enumerable.Range(0, Hours)
        .MinBy(hour => Bars.Concat(Lines)
            .Select(series => Math.Max(ShareAt(series, hour - 1), ShareAt(series, hour)))
            .DefaultIfEmpty()
            .Max());

    public static IReadOnlyList<double> SharesOf(DateStatistics dates)
    {
        var counts = MessagesOf(dates);
        double total = counts.Sum();
        return [.. counts.Select(count => total > 0 ? count * 100.0 / total : 0)];
    }

    public static IReadOnlyList<int> MessagesOf(DateStatistics dates)
    {
        var hours = dates.GroupedByHours;
        return [.. Enumerable.Range(0, Hours).Select(hour => hour < hours.Count ? hours[hour].MessagesCount : 0)];
    }

    private static double ShareAt(HourClockSeries series, int hour) =>
        series.Shares.Count == Hours ? series.Shares[(hour + Hours) % Hours] : 0;
}
