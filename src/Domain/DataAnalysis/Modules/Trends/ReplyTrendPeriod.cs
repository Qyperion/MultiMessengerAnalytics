namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>Pairs belong to the reply's period; the median is null for periods with too few.</summary>
public sealed record ReplyTrendPeriod
{
    public required DateTime PeriodStart { get; init; }
    public double? MedianResponseMinutes { get; init; }
}
