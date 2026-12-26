namespace MultiMessengerAnalytics.Application.Models;

public sealed record MediaComparisonViewModel
{
    public required string MediaType { get; init; }
    public required string UserName { get; init; }
    public int Count { get; init; }
}
