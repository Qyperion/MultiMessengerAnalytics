namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record InitiativeUserResult
{
    public required string UserId { get; init; }
    public required string Username { get; init; }
    public int InitiativesCount { get; init; }
    public double InitiativesPercentage { get; init; }
}
