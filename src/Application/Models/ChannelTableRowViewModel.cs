using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The channel scout fills <see cref="MessagesCount"/> and <see cref="PhotoSrc"/> later; a null count reads
/// "calculating".</summary>
public sealed class ChannelTableRowViewModel : IConversationListRow
{
    public ChannelTableRowViewModel(DtoChannel channel)
    {
        Id = channel.Id;
        ConversationId = channel.Id ?? string.Empty;
        PhotoSrc = channel.Photo?.PhotoSrc;
        Name = MemberDisplayName.OfProviderName(channel.Title, ConversationId);
        Username = channel.Username ?? string.Empty;
        SubscribersCount = channel.SubscribersCount;
        MessagesCount = channel.PeopleMessagesCount;
        LastMessageDate = channel.LastMessageDate;
    }

    public DialogId Id { get; }
    public string ConversationId { get; set; }
    public string? PhotoSrc { get; set; }
    public string Name { get; set; }
    public string Username { get; set; }
    public int SubscribersCount { get; set; }

    /// <summary>Null for the 0 a messenger's list gives for a channel whose count it does not tell.</summary>
    public int? ReportedSubscribersCount => SubscribersCount > 0 ? SubscribersCount : null;

    public static string UnreportedSubscribersHint(string messengerName) =>
        $"{messengerName} doesn't report a subscriber count for this channel";

    public int? MessagesCount { get; set; }
    public DateTime? LastMessageDate { get; set; }
}
