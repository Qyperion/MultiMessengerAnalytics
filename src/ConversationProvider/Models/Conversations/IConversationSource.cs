namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

public interface IConversationSource
{
    /// <summary>Every row the conversation holds, service messages included: what loading pages by.</summary>
    int? MessagesCount { get; set; }

    /// <summary>Of <see cref="MessagesCount"/>, the rows the analysis counts as no one's message — member events, renames,
    /// any other line of the service without an author — where the provider tells them apart before loading; null where it
    /// does not, as a live messenger's own count holds its service lines.</summary>
    int? ServiceMessagesCount { get; }

    /// <summary>Of <see cref="ServiceMessagesCount"/>, the joins, leaves and renames; null where the provider does not
    /// tell them apart before loading.</summary>
    int? MemberEventsCount { get; }

    string? LastMessageId { get; set; }
    DateTime? LastMessageDate { get; set; }

    /// <summary>Names the conversation's whole content where it can change without a new last message — an older
    /// message edited, deleted or reacted to in a newer copy of the same history; null where the provider cannot tell.</summary>
    string? ContentStamp { get; }

    /// <summary>What this conversation's messages carry, where a provider's chats differ by where each came from; null
    /// where the conversation tells what its provider's profile says every chat does.</summary>
    ProviderData? Data { get; }
}

public static class ConversationSourceCounts
{
    extension(IConversationSource source)
    {
        /// <summary>What a list of conversations shows: the people's messages, as the analysis counts them, where the
        /// provider tells; else all it holds.</summary>
        public int? PeopleMessagesCount => source.MessagesCount - (source.ServiceMessagesCount ?? 0);
    }
}
