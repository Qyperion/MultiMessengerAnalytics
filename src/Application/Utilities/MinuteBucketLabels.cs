using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>
/// One rule for every histogram of times. A bar reads in the unit of its end — minutes up to an hour, hours up to a
/// day, days beyond — when both its bounds are whole in it, and each bound in its own unit otherwise ("30 min – 2 h").
/// The first bar is "&lt;X" and the last "≥X", with X in the unit it has in the bar next to it.
/// </summary>
public static class MinuteBucketLabels
{
    private sealed record Unit(int Minutes, string Singular, string Plural);

    private static readonly Unit Minute = new(1, "min", "min");
    private static readonly Unit Hour = new(60, "h", "h");
    private static readonly Unit Day = new(60 * 24, "day", "days");

    private static readonly Unit[] LargestFirst = [Day, Hour, Minute];

    public static IReadOnlyList<string> Of(IReadOnlyList<MinuteBucket> bars) =>
        [.. bars.Select((bar, index) => Label(bar, index + 1 < bars.Count ? bars[index + 1] : null))];

    public static IReadOnlyList<ChartPoint> Points(IReadOnlyList<MinuteBucket> bars) =>
        [.. bars.Zip(Of(bars), (bar, label) => new ChartPoint { X = label, Y = bar.Count })];

    private static string Label(MinuteBucket bar, MinuteBucket? next)
    {
        if (bar.UntilMinutes is not { } until)
            return "≥" + Bound(bar.FromMinutes, OwnUnit(bar.FromMinutes));

        if (bar.FromMinutes > 0)
            return Range(bar.FromMinutes, until);

        var unit = next?.UntilMinutes is { } nextUntil ? SharedUnit(until, nextUntil) : null;
        return "<" + Bound(until, unit ?? OwnUnit(until));
    }

    private static string Range(int from, int until) => SharedUnit(from, until) is { } unit
        ? $"{NumberFormat.Integer(from / unit.Minutes)}–{Bound(until, unit)}"
        : $"{Bound(from, OwnUnit(from))} – {Bound(until, OwnUnit(until))}";

    private static Unit? SharedUnit(int from, int until) =>
        ScaleOf(until) is var unit && from % unit.Minutes == 0 && until % unit.Minutes == 0 ? unit : null;

    private static Unit ScaleOf(int minutes) => minutes <= Hour.Minutes ? Minute : minutes <= Day.Minutes ? Hour : Day;

    private static Unit OwnUnit(int minutes) =>
        LargestFirst.First(unit => unit.Minutes <= ScaleOf(minutes).Minutes && minutes % unit.Minutes == 0);

    private static string Bound(int minutes, Unit unit) =>
        NumberFormat.Quantity(minutes / unit.Minutes, unit.Singular, unit.Plural);
}
