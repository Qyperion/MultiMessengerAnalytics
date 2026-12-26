using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record MediaTypesViewModel
{
    public required MediaType Type { get; init; }
    public required string Name { get; init; }
    public int Value { get; init; }
}
