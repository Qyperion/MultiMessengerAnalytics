namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public sealed record InfluenceUserResult
{
    public required string UserId { get; init; }
    public required string Username { get; init; }

    public int ReceivedReactions { get; init; }

    /// <summary>Custom emoji stay in, folded and flagged: they are real received attention.</summary>
    public IReadOnlyList<ReactionCount> TopReceivedReactions { get; init; } = [];

    /// <summary>Self-replies excluded.</summary>
    public int ReceivedReplies { get; init; }

    /// <summary>Repliers and @-mentioners only; reactors never count, even when known.</summary>
    public int Reach { get; init; }

    public IReadOnlyList<FanCount> TopFans { get; init; } = [];

    public int ReceivedEngagement => ReceivedReactions + ReceivedReplies;
}
