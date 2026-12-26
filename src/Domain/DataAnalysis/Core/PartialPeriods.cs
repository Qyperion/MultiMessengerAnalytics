using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary><see cref="End"/> is the first day the data does not hold whole: today while the conversation goes on, the day
/// an import ends on, the day after a closed period.</summary>
/// <param name="LastDay">The last day of data nothing more comes to, an import's or a closed period's; null while the
/// conversation goes on.</param>
public readonly record struct CoveredDays(DateTime First, DateTime End, DateTime? LastDay = null);

/// <param name="CoveredTo">The last day held of a period that is not in progress: nothing more comes.</param>
public sealed record PartialPeriod(DateTime? CoveredFrom, bool InProgress, DateTime? CoveredTo = null)
{
    public bool LacksItsEnd => InProgress || CoveredTo is not null;
}

/// <summary>Only a first period begun partway through and a last one — still going on, or cut where the data ends — are
/// partial; an earlier period is whole however quiet — a chat that fell silent really did.</summary>
public static class PartialPeriods
{
    /// <param name="periodStart">Aligned as the axis aligns it.</param>
    public static PartialPeriod? Of(DateTime periodStart, ActivityChartGrouping grouping, CoveredDays covered) =>
        Of(periodStart, ActivityPeriods.ToPeriod(grouping), covered);

    public static PartialPeriod? Of(DateTime periodStart, TrendPeriodGrouping grouping, CoveredDays covered) =>
        Of(periodStart, TrendPeriods.ToPeriod(grouping), covered);

    /// <param name="covered">Of chats that may all have fallen silent long ago, up to their last active day.</param>
    /// <param name="today">The calendar's: a period over by it is not in progress, whenever its last message came.</param>
    public static PartialPeriod? Of(DateTime periodStart, ActivityChartGrouping grouping, CoveredDays covered, DateOnly today)
    {
        var period = ActivityPeriods.ToPeriod(grouping);
        bool isOver = PeriodCalendar.Next(periodStart, period) <= today.ToDateTime(TimeOnly.MinValue);
        return Of(periodStart, period, isOver ? covered with { LastDay = covered.End } : covered);
    }

    private static PartialPeriod? Of(DateTime periodStart, PeriodGrouping grouping, CoveredDays covered)
    {
        var next = PeriodCalendar.Next(periodStart, grouping);
        DateTime? coveredFrom = periodStart < covered.First ? covered.First : null;
        DateTime? coveredTo = covered.LastDay is { } lastDay && next > lastDay.AddDays(1) ? lastDay : null;
        bool inProgress = covered.LastDay is null && next > covered.End;
        return coveredFrom is null && coveredTo is null && !inProgress ? null : new PartialPeriod(coveredFrom, inProgress, coveredTo);
    }
}
