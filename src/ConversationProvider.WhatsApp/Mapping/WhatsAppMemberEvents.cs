using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>A group's event as the action of a message where the chat tells its events: its members and its maker by
/// their ids, the message itself no one's.</summary>
internal static class WhatsAppMemberEvents
{
    /// <returns>Null for an entry of no such event, and for one whose members are no one the chat knows — the owner of a
    /// session that has none — which stays a line of the service.</returns>
    public static DtoServiceAction? ActionOf(WhatsAppEntry entry, WhatsAppChatCast cast, ProviderData told)
    {
        if (!told.HasFlag(ProviderData.MemberEvents) || entry.Membership is not { } membership)
            return null;

        var by = membership.By is { } name ? cast.UserOfNamed(name) : null;
        if (membership.Type == DtoMembershipEventType.TitleChanged)
            return new DtoServiceAction { Type = membership.Type, ActorUserId = by?.Id.Id ?? string.Empty, NewTitle = membership.NewTitle };

        IEnumerable<DtoUser?> named = membership.IsOfTheOwner ? [cast.EventOwner] : membership.Members.Select(cast.UserOfNamed);
        List<string> members = [.. named.OfType<DtoUser>().Select(user => user.Id.Id).Distinct(StringComparer.Ordinal)];
        if (members.Count == 0)
            return null;

        // Members who came or went of themselves made the change; several of them, no one of them alone.
        var actor = membership.By is not null ? by?.Id.Id ?? string.Empty
            : members is [var only] ? only
            : string.Empty;
        return new DtoServiceAction { Type = membership.Type, AffectedUserIds = members, ActorUserId = actor };
    }
}
