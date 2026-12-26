namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

public sealed record BalanceTrendPeriod
{
    public required DateTime PeriodStart { get; init; }
    public int TotalMessages { get; init; }
    public required IReadOnlyDictionary<string, double> SharePercentByUserId { get; init; }

    /// <summary>0..1, 1 = perfectly even; <see langword="null"/> for periods with no attributable messages.</summary>
    public double? BalanceScore { get; init; }
}
