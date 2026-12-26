using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class BalanceBuilder
{
    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<BalanceTrendPeriod>> Build(
        List<MessageMetrics> facts, IReadOnlyList<string> userIds, TrendDateRange range)
    {
        if (userIds.Count == 0)
            return TrendGroupings.BuildAll<BalanceTrendPeriod>(_ => []);

        var userIdSet = userIds.ToHashSet(StringComparer.Ordinal);

        return TrendGroupings.Aggregate(
            facts, range,
            fact => fact.Message.Date,
            () => userIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal),
            (counts, fact) =>
            {
                if (fact.Message.IsAuthored && userIdSet.Contains(fact.Message.FromId))
                    counts[fact.Message.FromId]++;
            },
            (counts, start) =>
            {
                int total = counts.Values.Sum();
                var shares = PercentageShares.ByUserId(userIds, counts, total);

                return new BalanceTrendPeriod
                {
                    PeriodStart = start,
                    TotalMessages = total,
                    SharePercentByUserId = shares,
                    BalanceScore = total > 0 ? BalanceScore.FromSharePercentages(shares.Values, userIds.Count) : null,
                };
            });
    }
}
