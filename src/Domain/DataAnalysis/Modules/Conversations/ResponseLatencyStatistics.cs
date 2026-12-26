using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

/// <summary>Within sessions only: a gap across sessions is initiative territory, not answering speed.</summary>
public sealed class ResponseLatencyStatistics
{
    public IReadOnlyList<ResponseLatencyUserResult> UsersResults { get; } = [];

    public IReadOnlyDictionary<string, ResponseLatencyUserResult> ResultByUserId { get; }
        = new Dictionary<string, ResponseLatencyUserResult>();

    public ResponseLatencyStatistics(IReadOnlyList<DialogSession> sessions, IReadOnlyCollection<User> users)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(users);

        var gapsByUserId = CollectTurnGaps(sessions);

        UsersResults = users
            .Select(user => BuildUserResult(user.Id, gapsByUserId.GetValueOrDefault(user.Id)))
            .OrderBy(result => result.MedianResponse is null)
            .ThenBy(result => result.MedianResponse)
            .ThenBy(result => result.UserId, StringComparer.Ordinal)
            .ToList();

        ResultByUserId = UsersResults.ToDictionary(result => result.UserId, StringComparer.Ordinal);
    }

    private static Dictionary<string, List<TimeSpan>> CollectTurnGaps(IReadOnlyList<DialogSession> sessions)
    {
        var gapsByUserId = new Dictionary<string, List<TimeSpan>>(StringComparer.Ordinal);

        foreach (var session in sessions)
        {
            foreach (var (previous, answer) in session.Answers())
            {
                if (!gapsByUserId.TryGetValue(answer.FromId, out var gaps))
                    gapsByUserId[answer.FromId] = gaps = [];
                gaps.Add(answer.Date - previous.Date);
            }
        }

        return gapsByUserId;
    }

    private static ResponseLatencyUserResult BuildUserResult(string userId, List<TimeSpan>? gaps) =>
        gaps is { Count: >= StatisticsConstants.ResponseLatency.MinTurnsForMedian } reported
            ? new ResponseLatencyUserResult
            {
                UserId = userId,
                TurnsCount = reported.Count,
                MedianResponse = reported.Median(gap => gap),
                MeanResponse = TimeSpan.FromTicks((long)reported.Average(gap => gap.Ticks)),
                FastestResponse = reported.Min(),
                Percentile90Response = NearestRank(reported, StatisticsConstants.ResponseLatency.TailPercentile),
                WithinFiveMinutesPercent = WithinPercent(reported, StatisticsConstants.ResponseLatency.QuickAnswer),
                WithinFifteenMinutesPercent = WithinPercent(reported, StatisticsConstants.ResponseLatency.QuarterHourAnswer),
                WithinThirtyMinutesPercent = WithinPercent(reported, StatisticsConstants.ResponseLatency.HalfHourAnswer),
            }
            : new ResponseLatencyUserResult { UserId = userId, TurnsCount = gaps?.Count ?? 0 };

    private static TimeSpan NearestRank(List<TimeSpan> gaps, double percentile)
    {
        var sorted = gaps.Order().ToArray();
        int index = Math.Clamp((int)Math.Ceiling(percentile * sorted.Length) - 1, 0, sorted.Length - 1);
        return sorted[index];
    }

    private static double WithinPercent(List<TimeSpan> gaps, TimeSpan limit) =>
        100.0 * gaps.Count(gap => gap <= limit) / gaps.Count;
}
