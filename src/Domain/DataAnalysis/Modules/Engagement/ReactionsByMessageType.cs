using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public sealed record ReactionsByMessageType
{
    public MediaType MessageType { get; init; }
    public int MessagesCount { get; init; }
    public double MessagesWithReactionsPercentage { get; init; }
    public int TotalReactions { get; init; }
    public double AverageReactionsPerMessage { get; init; }
    public IReadOnlyList<ReactionCount> TopReactions { get; init; } = [];
}
