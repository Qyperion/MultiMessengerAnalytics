namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record YearlyShare
{
    public int Year { get; init; }
    public int TotalMessages { get; init; }
    public IReadOnlyDictionary<string, double> SharePercentByUserId { get; init; } = new Dictionary<string, double>();
    /// <summary>Same scale as the whole dialog's balance: 1 = perfectly even.</summary>
    public double BalanceScore { get; init; }
}
