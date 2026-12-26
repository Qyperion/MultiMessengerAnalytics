using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models;

public sealed class DialogTableRowViewModel : IConversationListRow
{
    public DialogTableRowViewModel(DtoDialog dialog, string? ownerUserId, string ownChatName = ProviderProfile.DefaultOwnChatName)
    {
        Id = dialog.Id;
        ConversationId = dialog.Id?.Id ?? string.Empty;
        IsSavedMessages = SavedMessages.Is(dialog, ownerUserId);
        PhotoSrc = IsSavedMessages ? null : dialog.Recipient?.Photo?.PhotoSrc;
        Name = IsSavedMessages
            ? ownChatName
            : dialog.Recipient is { } recipient ? MemberDisplayName.Of(recipient) : string.Empty;
        UserName = dialog.Recipient?.UserName ?? string.Empty;
        Phone = dialog.Recipient?.Phone ?? string.Empty;
        MessagesCount = dialog.PeopleMessagesCount;
        LastMessageDate = dialog.LastMessageDate;
    }

    public DialogId Id { get; }
    public string ConversationId { get; set; }
    public bool IsSavedMessages { get; }
    public string? PhotoSrc { get; set; }
    public string Name { get; set; }
    public string UserName { get; set; }
    public string Phone { get; set; }
    public int? MessagesCount { get; set; }
    public DateTime? LastMessageDate { get; set; }
}
