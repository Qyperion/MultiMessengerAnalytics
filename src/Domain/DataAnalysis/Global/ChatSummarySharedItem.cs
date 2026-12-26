namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>A link or a forwarded message posted in a chat, kept only as a hash of what it points at
/// (<see cref="SharedContent"/>), so Global can follow it from chat to chat without its text.</summary>
public sealed record ChatSummarySharedItem
{
    public long Key { get; init; }
    public DateTime Date { get; init; }
    public bool IsOwner { get; init; }
}
