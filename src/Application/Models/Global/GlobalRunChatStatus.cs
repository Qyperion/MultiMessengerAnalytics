namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record GlobalRunChatStatus
{
    public required GlobalRunChat Chat { get; init; }
    public GlobalRunChatState State { get; init; }

    public string? Reason { get; init; }

    /// <summary>Also null for a chat that failed before it began.</summary>
    public TimeSpan? Duration { get; init; }
}
