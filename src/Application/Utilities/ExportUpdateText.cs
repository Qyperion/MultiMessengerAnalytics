using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>The words of the review a new export gets before it replaces anything.</summary>
public static class ExportUpdateText
{
    /// <summary>Beyond this many, the rest of the chats are only counted.</summary>
    public const int NamedChats = 5;

    public const string AccountRule =
        "An export of the whole account replaces the chats: a chat it does not hold is removed, with its Global summary.";

    public const string PartRule =
        "A new archive replaces only the chats of the archive it renews: a chat it does not hold is removed, with its Global summary; the chats of the other archives stay.";

    public const string ReadFailed = "The new export could not be read, and nothing has changed. Choose the file again.";

    public const string ApplyFailed = "The new export could not be applied, and your chats are as they were. Choose the file again.";

    /// <summary>Null when the list is empty.</summary>
    /// <param name="ownerUserId">Names the chat with oneself as the lists do.</param>
    public static string? Chats(
        IReadOnlyList<ChangedConversation> conversations, string? ownerUserId = null, string ownChatName = ProviderProfile.DefaultOwnChatName)
    {
        if (conversations.Count == 0)
            return null;

        List<string> names = [.. conversations.Take(NamedChats).Select(conversation => $"“{NameOf(conversation, ownerUserId, ownChatName)}”")];
        if (conversations.Count > NamedChats)
            names.Add($"{NumberFormat.Integer(conversations.Count - NamedChats)} more");

        return $"{NumberFormat.Quantity(conversations.Count, "chat")}: {TextList.JoinWithAnd(names)}";
    }

    public static string Unchanged(int count) => NumberFormat.Quantity(count, "chat");

    private static string NameOf(ChangedConversation conversation, string? ownerUserId, string ownChatName) =>
        conversation.Kind == ConversationKind.Private && SavedMessages.Is(conversation.Id, ownerUserId) ? ownChatName : conversation.Name;
}
