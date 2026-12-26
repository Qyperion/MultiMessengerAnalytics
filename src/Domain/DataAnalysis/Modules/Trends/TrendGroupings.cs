using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class TrendGroupings
{
    private static readonly TrendPeriodGrouping[] All = Enum.GetValues<TrendPeriodGrouping>();

    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<TResult>> BuildAll<TResult>(
        Func<TrendPeriodGrouping, IReadOnlyList<TResult>> buildForGrouping) =>
        All.ToDictionary(grouping => grouping, buildForGrouping);

    /// <summary>The items of every period of the range, folded into one result per period.</summary>
    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<TResult>> Aggregate<TItem, TAccumulator, TResult>(
        IEnumerable<TItem> items,
        TrendDateRange range,
        Func<TItem, DateTime> dateSelector,
        Func<TAccumulator> accumulatorFactory,
        Action<TAccumulator, TItem> accumulate,
        Func<TAccumulator, DateTime, TResult> resultFactory) =>
        BuildAll(grouping => PeriodBucketer.Aggregate(
            range.First, range.Last, TrendPeriods.ToPeriod(grouping), items, dateSelector, accumulatorFactory, accumulate, resultFactory));
}
