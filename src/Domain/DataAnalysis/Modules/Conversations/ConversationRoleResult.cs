namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record ConversationRoleResult
{
    public required string UserId { get; init; }
    public required string Username { get; init; }
    public int KillerCount { get; init; }
    public int ReviverCount { get; init; }
    public int NetReviverScore { get; init; }
}
