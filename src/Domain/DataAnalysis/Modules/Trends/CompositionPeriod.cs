namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary><see cref="Counts"/> holds every category, zero-filled.</summary>
public sealed record CompositionPeriod
{
    public required DateTime PeriodStart { get; init; }
    public int TotalMessages { get; init; }
    public required IReadOnlyDictionary<MessageCompositionCategory, int> Counts { get; init; }
}
