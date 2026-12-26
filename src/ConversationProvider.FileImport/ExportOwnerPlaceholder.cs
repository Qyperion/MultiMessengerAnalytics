using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>
/// The account's owner in a group read before anything told who the owner is. A reader writes the owner's part in the
/// group's events — "you" added, removed, joining by a link — under this user and lists it among the group's
/// participants, though never as an author. Before the file is kept, the import puts the owner in its place: the one a
/// file names, the account the session keeps, or the author the user picks. When no author is the account's own, the
/// owner is taken out of those events, and an event of no one else is left out, as a line of the service.
/// </summary>
public static class ExportOwnerPlaceholder
{
    // Every reader makes its ids of digits, so no person ever takes this one.
    public const string UserId = "you";

    private const string Name = "You";

    public static DtoUser User => new() { Id = UserId, FirstName = Name, UserName = string.Empty };

    internal static bool IsNamedIn(DtoMessage message) =>
        message.FromId == UserId
        || (message.ServiceAction is { } action && (action.ActorUserId == UserId || action.AffectedUserIds?.Contains(UserId) == true))
        || message.ServiceEvent?.ActorUserId == UserId
        || message.Reactions?.Any(reaction => reaction.ReactorUserIds?.Contains(UserId) == true) == true
        || message.ForwardInfo?.SourceUserId == UserId;

    internal static bool IsAmong(IEnumerable<DtoUser> users) => users.Any(user => user.Id.Id == UserId);
}
