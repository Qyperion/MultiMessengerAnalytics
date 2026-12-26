using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class InitiativeTrendsBuilder
{
    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<InitiativeTrendPeriod>> Build(
        IReadOnlyList<InitiativeEvent> events, IReadOnlyList<string> userIds)
    {
        if (events.Count == 0 || userIds.Count == 0)
            return TrendGroupings.BuildAll<InitiativeTrendPeriod>(_ => []);

        var range = new TrendDateRange(events.Min(e => e.Date), events.Max(e => e.Date));
        return TrendGroupings.Aggregate(
            events, range,
            initiative => initiative.Date,
            () => userIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal),
            (counts, initiative) => counts.IncrementIfPresent(initiative.UserId),
            (counts, start) =>
            {
                int total = counts.Values.Sum();
                return new InitiativeTrendPeriod
                {
                    PeriodStart = start,
                    Total = total,
                    SharePercentByUserId = PercentageShares.ByUserId(userIds, counts, total),
                };
            });
    }
}
