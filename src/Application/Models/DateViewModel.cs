namespace MultiMessengerAnalytics.Application.Models;

public sealed record DateViewModel
{
    public required string Name { get; init; }
    public int Value { get; init; }
}
