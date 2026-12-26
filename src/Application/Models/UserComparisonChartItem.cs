namespace MultiMessengerAnalytics.Application.Models;

public sealed record UserComparisonChartItem
{
    public required string Category { get; init; }
    public required string UserName { get; init; }
    public int Count { get; init; }
}
