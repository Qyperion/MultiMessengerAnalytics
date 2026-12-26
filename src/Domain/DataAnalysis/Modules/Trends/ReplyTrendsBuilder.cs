using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class ReplyTrendsBuilder
{
    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<ReplyTrendPeriod>> Build(
        IReadOnlyList<ReplyPair> pairs, IReadOnlyList<Message> ordered)
    {
        if (pairs.Count == 0)
            return TrendGroupings.BuildAll<ReplyTrendPeriod>(_ => []);

        var range = new TrendDateRange(
            pairs.Min(pair => ordered[pair.ReplyIndex].Date),
            pairs.Max(pair => ordered[pair.ReplyIndex].Date));
        return TrendGroupings.Aggregate(
            pairs, range,
            pair => ordered[pair.ReplyIndex].Date,
            () => new List<double>(),
            (bucket, pair) => bucket.Add(pair.ResponseTimeMinutes),
            (times, start) => new ReplyTrendPeriod
            {
                PeriodStart = start,
                MedianResponseMinutes = times.Count >= StatisticsConstants.Trends.MinRepliesForPeriodMedian ? times.Median(x => x) : null,
            });
    }
}
