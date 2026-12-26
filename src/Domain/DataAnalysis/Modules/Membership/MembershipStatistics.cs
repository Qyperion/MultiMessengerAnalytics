using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

public sealed record MembershipEvent(
    DateTime Date,
    MembershipEventType Type,
    IReadOnlyList<string> AffectedUserIds,
    string? ActorUserId,
    string? NewTitle);

public sealed class MembershipStatistics
{
    public IReadOnlyList<MembershipEvent> Events { get; }

    /// <summary>People, not events, as the growth curve counts them: an event adding two counts two, a self join that names
    /// only its actor counts once.</summary>
    public int JoinedCount { get; }

    /// <inheritdoc cref="JoinedCount"/>
    public int LeftCount { get; }

    public MembershipStatistics(IReadOnlyCollection<Message> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        Events = messages
            .Where(message => message.ServiceAction is not null)
            .InSentOrder()
            .Select(message =>
            {
                // The Where above kept only the messages that carry a service action.
                var action = message.ServiceAction!;
                return new MembershipEvent(message.Date, action.Type, action.AffectedUserIds, action.ActorUserId, action.NewTitle);
            })
            .ToList();

        JoinedCount = PeopleOf(MembershipEventType.Joined);
        LeftCount = PeopleOf(MembershipEventType.Left);
    }

    private int PeopleOf(MembershipEventType type) =>
        Events
            .Where(membershipEvent => membershipEvent.Type == type)
            .Sum(membershipEvent => Math.Max(1, membershipEvent.AffectedUserIds.Count));
}
