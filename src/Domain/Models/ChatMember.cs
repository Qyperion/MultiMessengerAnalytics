namespace MultiMessengerAnalytics.Domain.Models;

/// <summary>
/// Current state, while the service-message timeline is history: a rejoined member carries only the latest join, the
/// creator neither a join date nor an inviter.
/// </summary>
/// <param name="JoinedDate">In the same zone as message dates.</param>
public sealed record ChatMember(
    string UserId,
    DateTime? JoinedDate,
    string? InviterUserId,
    ChatMemberRank Rank);
