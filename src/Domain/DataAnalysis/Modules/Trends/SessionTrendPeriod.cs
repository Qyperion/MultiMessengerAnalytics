using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>
/// A session belongs to its <see cref="DialogSession.Start"/> period, never split; medians are <see langword="null"/>
/// for periods with too few sessions, so one outlier month never reads as a trend.
/// </summary>
public sealed record SessionTrendPeriod
{
    public required DateTime PeriodStart { get; init; }
    public int SessionsCount { get; init; }
    public int TotalMessages { get; init; }
    public double? MeanMessagesPerSession { get; init; }
    public double? MedianMessagesPerSession { get; init; }
    public TimeSpan? MedianDuration { get; init; }

    /// <summary>Silence before a session; counts only sessions that have one.</summary>
    public TimeSpan? MedianGapBefore { get; init; }

    public double? SingleMessageSessionSharePercent { get; init; }
    public required IReadOnlyDictionary<string, int> StarterCountByUserId { get; init; }
}
