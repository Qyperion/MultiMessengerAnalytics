using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class CompositionBuilder
{
    private static readonly MessageCompositionCategory[] Categories = Enum.GetValues<MessageCompositionCategory>();

    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<CompositionPeriod>> Build(
        List<MessageMetrics> facts, TrendDateRange range) =>
        // A service line may fall in a period before or after every one of the range.
        TrendGroupings.BuildAll(grouping => BuildForGrouping(
            facts.Where(fact => range.HasPeriodOf(fact.Message.Date, TrendPeriods.ToPeriod(grouping))),
            range, grouping, fact => fact.Message.Date, fact => fact.Category));

    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<CompositionPeriod>> Build<TFact>(
        IReadOnlyList<TFact> facts, TrendDateRange range,
        Func<TFact, DateTime> dateOf, Func<TFact, MessageCompositionCategory> categoryOf) =>
        TrendGroupings.BuildAll(grouping => BuildForGrouping(facts, range, grouping, dateOf, categoryOf));

    private static IReadOnlyList<CompositionPeriod> BuildForGrouping<TFact>(
        IEnumerable<TFact> facts, TrendDateRange range, TrendPeriodGrouping grouping,
        Func<TFact, DateTime> dateOf, Func<TFact, MessageCompositionCategory> categoryOf) =>
        PeriodBucketer.Aggregate(
            range.First, range.Last, TrendPeriods.ToPeriod(grouping), facts,
            dateOf,
            () => new int[Categories.Length],
            (counts, fact) => counts[(int)categoryOf(fact)]++,
            (counts, start) => new CompositionPeriod
            {
                PeriodStart = start,
                TotalMessages = counts.Sum(),
                Counts = Categories.ToDictionary(category => category, category => counts[(int)category]),
            });
}
