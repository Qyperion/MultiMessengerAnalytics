using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>Month names stay English like the rest of the interface; a day label follows the regional format.</summary>
public static class PeriodLabel
{
    public static string Format(DateTime periodStart, ActivityChartGrouping grouping) => grouping switch
    {
        ActivityChartGrouping.Day => DateFormat.Day(periodStart),
        ActivityChartGrouping.Week => $"Week {ISOWeek.GetWeekOfYear(periodStart).ToString(CultureInfo.InvariantCulture)}, {ISOWeek.GetYear(periodStart).ToString(CultureInfo.InvariantCulture)}",
        ActivityChartGrouping.Month => Month(periodStart),
        ActivityChartGrouping.Quarter => Quarter(periodStart),
        ActivityChartGrouping.Year => Year(periodStart),
        _ => throw new ArgumentOutOfRangeException(nameof(grouping)),
    };

    public static string Format(DateTime periodStart, TrendPeriodGrouping grouping) => grouping switch
    {
        TrendPeriodGrouping.Month => Month(periodStart),
        TrendPeriodGrouping.Quarter => Quarter(periodStart),
        TrendPeriodGrouping.Year => Year(periodStart),
        _ => throw new ArgumentOutOfRangeException(nameof(grouping)),
    };

    public static string Month(DateTime date) => $"{MonthName(date)} {Year(date)}";

    public static string FullMonthName(DateTime date) => CalendarNames.Month(date.Month);

    public static string PartialNote(PartialPeriod period) => period switch
    {
        { CoveredFrom: { } from, CoveredTo: { } to } => $"from {DayAndMonth(from)} to {DayAndMonth(to)}",
        { CoveredTo: { } to } => $"to {DayAndMonth(to)}",
        { CoveredFrom: { } from, InProgress: true } => $"from {DayAndMonth(from)} · in progress",
        { CoveredFrom: { } from } => $"from {DayAndMonth(from)}",
        _ => "in progress",
    };

    /// <summary>Why a year the data reaches only to <paramref name="lastDay"/> is not whole; null when it is.</summary>
    /// <param name="historyGoesOn">False for an imported export, whose year holds all it ever will.</param>
    public static string? UnfinishedYearNote(int year, DateTime lastDay, bool historyGoesOn) =>
        historyGoesOn ? $"{year} is not over yet"
        : lastDay is { Month: 12, Day: 31 } ? null
        : $"the data ends on {DayAndMonth(lastDay)} {Year(lastDay)}";

    /// <summary>The same for a year that is over, though no one wrote to its end.</summary>
    public static string LastMessageNote(DateTime lastDay) => $"the last message was on {DayAndMonth(lastDay)} {Year(lastDay)}";

    /// <summary>Why a year-over-year change is not between two whole years; null when both are whole.</summary>
    /// <param name="toUnfinished"><see cref="UnfinishedYearNote"/> of the later year; null when it is whole.</param>
    public static string? YearChangeNote(
        int fromYear, DateTime? fromCoveredFrom, string? toUnfinished, string historyBegan, string separator)
    {
        if (fromCoveredFrom is null && toUnfinished is null)
            return null;

        string comparedWith = fromCoveredFrom is { } from
            ? $"Compared with {fromYear} from {DayAndMonth(from)}, {historyBegan}"
            : $"Compared with the whole of {fromYear}";
        return toUnfinished is null ? $"{comparedWith}." : $"{comparedWith}{separator}{toUnfinished}.";
    }

    public static string DayAndMonth(DateTime date) =>
        $"{date.Day.ToString(CultureInfo.InvariantCulture)} {FullMonthName(date)}";

    public static string DayRange(TimePeriod days) =>
        $"{DateFormat.Day(days.StartOfPeriod)} – {DateFormat.Day(days.EndOfPeriod)}";

    public static string DayRange(DateTime firstMoment, DateTime lastMoment, DayBoundary dayBoundary) =>
        DayRange(new TimePeriod(dayBoundary.DayOf(firstMoment), dayBoundary.DayOf(lastMoment)));

    public static string MonthRange(DateTime first, DateTime last) =>
        first.Year != last.Year ? $"{Month(first)} – {Month(last)}"
        : first.Month != last.Month ? $"{MonthName(first)} – {Month(last)}"
        : Month(first);

    private static string MonthName(DateTime date) => CalendarNames.ShortMonth(date.Month);

    private static string Quarter(DateTime date) => $"Q{date.ToQuarterNumber()} {Year(date)}";

    private static string Year(DateTime date) => date.Year.ToString(CultureInfo.InvariantCulture);
}
