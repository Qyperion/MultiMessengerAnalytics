using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The single source of calendar periodization.</summary>
internal static class PeriodCalendar
{
    /// <param name="dayBoundary">Required for <see cref="PeriodGrouping.Day"/>, ignored by the longer periods.</param>
    public static DateTime Align(DateTime date, PeriodGrouping grouping, DayBoundary? dayBoundary = null) => grouping switch
    {
        PeriodGrouping.Day => RequireDayBoundary(dayBoundary).DayOf(date),
        PeriodGrouping.Week => date.StartOfWeek(DayOfWeek.Monday),
        PeriodGrouping.Month => date.StartOfMonth(),
        PeriodGrouping.Quarter => date.StartOfQuarter(),
        PeriodGrouping.Year => date.StartOfYear(),
        _ => throw new ArgumentOutOfRangeException(nameof(grouping)),
    };

    public static DateTime Next(DateTime periodStart, PeriodGrouping grouping) => grouping switch
    {
        PeriodGrouping.Day => periodStart.AddDays(1),
        PeriodGrouping.Week => periodStart.AddDays(7),
        PeriodGrouping.Month => periodStart.AddMonths(1),
        PeriodGrouping.Quarter => periodStart.AddMonths(3),
        PeriodGrouping.Year => periodStart.AddYears(1),
        _ => throw new ArgumentOutOfRangeException(nameof(grouping)),
    };

    public static List<DateTime> EnumerateStarts(
        DateTime first, DateTime last, PeriodGrouping grouping, DayBoundary? dayBoundary = null)
    {
        var lastStart = Align(last, grouping, dayBoundary);
        var starts = new List<DateTime>();
        for (var start = Align(first, grouping, dayBoundary); start <= lastStart; start = Next(start, grouping))
            starts.Add(start);
        return starts;
    }

    public static Dictionary<DateTime, int> BuildIndex(IReadOnlyList<DateTime> starts)
    {
        var indexByStart = new Dictionary<DateTime, int>(starts.Count);
        for (int i = 0; i < starts.Count; i++)
            indexByStart[starts[i]] = i;
        return indexByStart;
    }

    // No silent midnight: a day count that forgot the configured boundary would disagree with every other day count.
    private static DayBoundary RequireDayBoundary(DayBoundary? dayBoundary) =>
        dayBoundary ?? throw new ArgumentNullException(nameof(dayBoundary), "Day periods follow the configured day boundary.");
}
