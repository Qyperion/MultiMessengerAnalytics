namespace MultiMessengerAnalytics.Domain.Models;

public sealed record MessageServiceAction
{
    public MembershipEventType Type { get; init; }
    public IReadOnlyList<string> AffectedUserIds { get; init; } = [];

    /// <summary>The affected id itself for a self join/leave; null when the provider did not attribute it.</summary>
    public string? ActorUserId { get; init; }

    public string? NewTitle { get; init; }
}
