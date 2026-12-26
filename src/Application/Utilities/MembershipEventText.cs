using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class MembershipEventText
{
    public static string NoHistory(ShownPeriod period) => period.IsAllTime
        ? "No join, leave, or rename history is available for this group."
        : $"No join, leave, or rename is recorded {period.InPeriod}.";

    /// <param name="names">An id missing here (left before the roster was read) is written out like a name-less
    /// account.</param>
    public static string Describe(MembershipEvent membershipEvent, IReadOnlyDictionary<string, string> names) =>
        Describe(membershipEvent.Type, membershipEvent.AffectedUserIds, membershipEvent.ActorUserId, membershipEvent.NewTitle, names);

    /// <inheritdoc cref="Describe(MembershipEvent, IReadOnlyDictionary{string, string})"/>
    public static string Describe(MessageServiceAction action, IReadOnlyDictionary<string, string> names) =>
        Describe(action.Type, action.AffectedUserIds, action.ActorUserId, action.NewTitle, names);

    private static string Describe(
        MembershipEventType type,
        IReadOnlyList<string> affectedUserIds,
        string? actorUserId,
        string? newTitle,
        IReadOnlyDictionary<string, string> names)
    {
        switch (type)
        {
            case MembershipEventType.TitleChanged:
                {
                    var renamed = string.IsNullOrWhiteSpace(newTitle) ? "the group" : $"the group to “{newTitle}”";
                    return string.IsNullOrEmpty(actorUserId)
                        ? $"Renamed {renamed}"
                        : $"{ResolveName(actorUserId, names)} renamed {renamed}";
                }

            case MembershipEventType.Joined:
                {
                    var who = AffectedNames(affectedUserIds, actorUserId, names);
                    return IsByAnother(affectedUserIds, actorUserId)
                        ? $"{who} joined — added by {ResolveName(actorUserId, names)}"
                        : $"{who} joined";
                }

            case MembershipEventType.Left:
                {
                    var who = AffectedNames(affectedUserIds, actorUserId, names);
                    return IsByAnother(affectedUserIds, actorUserId)
                        ? $"{who} removed by {ResolveName(actorUserId, names)}"
                        : $"{who} left";
                }

            default:
                return "Membership changed";
        }
    }

    private static string ResolveName(string? id, IReadOnlyDictionary<string, string> names) =>
        string.IsNullOrEmpty(id) ? "Someone" : names.TryGetValue(id, out var name) ? name : MemberDisplayName.Of(id, id);

    // With no one named the change is its actor's own.
    private static bool IsByAnother(IReadOnlyList<string> affectedUserIds, string? actorUserId) =>
        !string.IsNullOrEmpty(actorUserId) && affectedUserIds.Count > 0 && (affectedUserIds.Count > 1 || affectedUserIds[0] != actorUserId);

    private static string AffectedNames(
        IReadOnlyList<string> affectedUserIds, string? actorUserId, IReadOnlyDictionary<string, string> names) =>
        affectedUserIds.Count == 0
            ? ResolveName(actorUserId, names)
            : string.Join(", ", affectedUserIds.Select(id => ResolveName(id, names)));
}
