namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

public sealed record HourlyYearActivity
{
    public int Year { get; init; }
    public required IReadOnlyList<int> CountsByHour { get; init; }
    public int TotalForYear { get; init; }
}
