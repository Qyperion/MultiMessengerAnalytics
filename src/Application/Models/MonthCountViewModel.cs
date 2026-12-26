namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Value is null outside the shown period, so the chart leaves a gap instead of a zero.</summary>
public sealed record MonthCountViewModel
{
    public required string Name { get; init; }
    public int? Value { get; init; }
}
