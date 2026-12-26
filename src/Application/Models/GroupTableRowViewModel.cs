using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The background group scout fills <see cref="MessagesCount"/> and <see cref="PhotoSrc"/> later.</summary>
public sealed class GroupTableRowViewModel : IConversationListRow
{
    public GroupTableRowViewModel(DtoChat chat)
    {
        Id = chat.Id;
        ConversationId = chat.Id ?? string.Empty;
        PhotoSrc = chat.Photo?.PhotoSrc;
        Name = MemberDisplayName.OfProviderName(chat.Title, ConversationId);
        MembersCount = chat.MembersCount;
        MessagesCount = chat.PeopleMessagesCount;
        LastMessageDate = chat.LastMessageDate;
    }

    public DialogId Id { get; }
    public string ConversationId { get; set; }
    public string? PhotoSrc { get; set; }
    public string Name { get; set; }
    public int MembersCount { get; set; }

    /// <summary>Null for the 0 Telegram reports for a group the account left or can no longer access.</summary>
    public int? ReportedMembersCount => MembersCount > 0 ? MembersCount : null;

    public static string UnreportedMembersHint(string messengerName) =>
        $"{messengerName} doesn't report a member count for this group";

    public int? MessagesCount { get; set; }
    public DateTime? LastMessageDate { get; set; }
}
