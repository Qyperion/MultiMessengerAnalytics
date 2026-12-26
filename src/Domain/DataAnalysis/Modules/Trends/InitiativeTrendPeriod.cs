namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>An initiative is the opener or the first message after a silence of at least the configured gap.</summary>
public sealed record InitiativeTrendPeriod
{
    public required DateTime PeriodStart { get; init; }
    public int Total { get; init; }
    public required IReadOnlyDictionary<string, double> SharePercentByUserId { get; init; }
}
