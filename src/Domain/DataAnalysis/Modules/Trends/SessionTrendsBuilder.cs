using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class SessionTrendsBuilder
{
    private const int MinForMedian = StatisticsConstants.Trends.MinSessionsForPeriodMedian;

    public static IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<SessionTrendPeriod>> Build(
        IReadOnlyList<DialogSession> sessions, IReadOnlyList<string> userIds)
    {
        if (sessions.IsEmpty())
            return TrendGroupings.BuildAll<SessionTrendPeriod>(_ => []);

        var range = new TrendDateRange(sessions.Min(s => s.Start), sessions.Max(s => s.Start));
        return TrendGroupings.Aggregate(
            sessions, range,
            session => session.Start,
            () => new List<DialogSession>(),
            (bucket, session) => bucket.Add(session),
            (periodSessions, start) => BuildPeriod(periodSessions, userIds, start));
    }

    private static SessionTrendPeriod BuildPeriod(
        List<DialogSession> periodSessions, IReadOnlyList<string> userIds, DateTime periodStart)
    {
        int count = periodSessions.Count;
        bool enoughForMedian = count >= MinForMedian;
        var gapSessions = periodSessions.Where(session => session.GapBefore.HasValue).ToList();

        return new SessionTrendPeriod
        {
            PeriodStart = periodStart,
            SessionsCount = count,
            TotalMessages = periodSessions.Sum(session => session.Messages.Count),
            MeanMessagesPerSession = count > 0 ? periodSessions.Average(session => session.Messages.Count) : null,
            MedianMessagesPerSession = enoughForMedian ? periodSessions.Median(session => session.Messages.Count) : null,
            MedianDuration = enoughForMedian ? periodSessions.Median(session => session.Duration) : null,
            MedianGapBefore = gapSessions.Count >= MinForMedian ? gapSessions.Median(session => session.GapBefore.GetValueOrDefault()) : null,
            SingleMessageSessionSharePercent = count > 0 ? PercentageShares.Of(periodSessions.Count(session => session.Messages.Count == 1), count) : null,
            StarterCountByUserId = userIds.ToDictionary(
                id => id,
                id => periodSessions.Count(session => string.Equals(session.StarterUserId, id, StringComparison.Ordinal)),
                StringComparer.Ordinal),
        };
    }
}
