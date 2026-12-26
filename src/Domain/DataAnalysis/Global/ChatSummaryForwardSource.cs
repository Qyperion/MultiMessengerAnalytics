namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Where the owner's forwards in one chat came from; every source that hides itself counts as one.</summary>
public sealed record ChatSummaryForwardSource
{
    public string Name { get; init; } = string.Empty;
    public bool IsHidden { get; init; }
    public int Count { get; init; }

    /// <summary>The account of the person whose message was forwarded; null for a channel or a hidden author.</summary>
    public string? SourceUserId { get; init; }
}
