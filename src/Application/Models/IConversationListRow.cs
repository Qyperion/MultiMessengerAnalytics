using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>A row of a conversation list; the shared columns are keyed by these properties' names.</summary>
public interface IConversationListRow
{
    DialogId Id { get; }

    string ConversationId { get; }

    string Name { get; }

    string? PhotoSrc { get; }

    /// <summary>Only a private chat can be the chat with oneself.</summary>
    bool IsSavedMessages => false;

    /// <summary>The people's messages; null until the scout counts them.</summary>
    int? MessagesCount { get; }

    DateTime? LastMessageDate { get; }
}
