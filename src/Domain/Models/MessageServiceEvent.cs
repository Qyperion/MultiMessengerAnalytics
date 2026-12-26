namespace MultiMessengerAnalytics.Domain.Models;

/// <summary>A service line other than a member event, a rename or a call; like those it is no one's message.</summary>
public sealed record MessageServiceEvent
{
    public ServiceEventKind Kind { get; init; }
    public string? ActorUserId { get; init; }

    /// <summary>The pinned message of a <see cref="ServiceEventKind.Pinned"/> event.</summary>
    public string? TargetMessageId { get; init; }

    /// <summary>The new setting (a timer in seconds, a theme's emoji), a gift's kind, or the provider's own name of an
    /// <see cref="ServiceEventKind.Other"/> event.</summary>
    public string? Value { get; init; }
}
