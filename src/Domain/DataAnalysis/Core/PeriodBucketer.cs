namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class PeriodBucketer
{
    /// <summary>For several series sharing one axis.</summary>
    public static IReadOnlyList<TResult> Aggregate<TItem, TAccumulator, TResult>(
        IReadOnlyList<DateTime> starts,
        PeriodGrouping grouping,
        IEnumerable<TItem> items,
        Func<TItem, DateTime> dateSelector,
        Func<TAccumulator> accumulatorFactory,
        Action<TAccumulator, TItem> accumulate,
        Func<TAccumulator, DateTime, TResult> resultFactory,
        DayBoundary? dayBoundary = null)
    {
        var indexByStart = PeriodCalendar.BuildIndex(starts);

        var accumulators = new TAccumulator[starts.Count];
        for (int i = 0; i < starts.Count; i++)
            accumulators[i] = accumulatorFactory();

        foreach (var item in items)
            accumulate(accumulators[indexByStart[PeriodCalendar.Align(dateSelector(item), grouping, dayBoundary)]], item);

        var result = new TResult[starts.Count];
        for (int i = 0; i < starts.Count; i++)
            result[i] = resultFactory(accumulators[i], starts[i]);

        return result;
    }

    /// <summary>The range may be wider than the items, for an axis shared across series.</summary>
    public static IReadOnlyList<TResult> Aggregate<TItem, TAccumulator, TResult>(
        DateTime first,
        DateTime last,
        PeriodGrouping grouping,
        IEnumerable<TItem> items,
        Func<TItem, DateTime> dateSelector,
        Func<TAccumulator> accumulatorFactory,
        Action<TAccumulator, TItem> accumulate,
        Func<TAccumulator, DateTime, TResult> resultFactory,
        DayBoundary? dayBoundary = null) =>
        Aggregate(
            PeriodCalendar.EnumerateStarts(first, last, grouping, dayBoundary),
            grouping, items, dateSelector, accumulatorFactory, accumulate, resultFactory, dayBoundary);
}
