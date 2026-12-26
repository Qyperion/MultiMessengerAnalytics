using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>A history whose last message lies further back than the "Last 12 months" preset reaches: its timeline ends with
/// its messages instead of running on through empty years, and its header says how long ago it fell silent.</summary>
public static class LongSilence
{
    /// <param name="today">The day the period presets count back from: for a source with nothing newer to give, the day
    /// its data ends.</param>
    public static bool Follows(DateOnly lastMessageDay, DateOnly today) =>
        AnalysisPeriod.LastTwelveMonths.Bounds(today) is { } lastYear && lastMessageDay < DateOnly.FromDateTime(lastYear.From);

    /// <summary>Null unless a long silence <see cref="Follows"/> the last message.</summary>
    public static string? HeaderFact(DateOnly lastMessageDay, DateOnly today) => Follows(lastMessageDay, today)
        ? $"Last message {DateFormat.Day(lastMessageDay)} · {NumberFormat.Quantity(WholeYearsBetween(lastMessageDay, today), "year")} ago"
        : null;

    /// <summary>Where a time axis from <paramref name="axisStart"/> to <paramref name="axisEnd"/> ends: after a long
    /// silence, soon after the last message, with a tail of a tenth of the shown width; otherwise where it was asked
    /// to.</summary>
    /// <param name="today">The day the shown days end on.</param>
    public static DateTime AxisEnd(DateTime axisStart, DateTime axisEnd, DateOnly lastMessageDay, DateOnly today)
    {
        if (!Follows(lastMessageDay, today))
            return axisEnd;

        var lastDayEnd = lastMessageDay.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var cut = lastDayEnd + (lastDayEnd - axisStart) * (TailShare / (1 - TailShare));
        return cut < axisEnd ? cut : axisEnd;
    }

    private const double TailShare = 0.1;

    public static int WholeYearsBetween(DateOnly from, DateOnly to)
    {
        int years = to.Year - from.Year;
        return from.AddYears(years) > to ? years - 1 : years;
    }
}
