using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>A chat of a corpus or of a part: which rows it is read from, and its row of the list of chats.</summary>
internal sealed record ExportCorpusEntry(ExportCorpusChat Chat, IConversationSource Source)
{
    public ChangedConversation Change => new(Chat.Kind, Chat.Id, Source switch
    {
        DtoDialog dialog => dialog.Recipient?.FullName is { Length: > 0 } name ? name : Chat.Id,
        DtoChat chat => chat.Title,
        DtoChannel channel => channel.Title,
        _ => Chat.Id,
    });

    public bool IsSameChatAs(ExportCorpusEntry other) => Chat.Kind == other.Chat.Kind && Chat.Id == other.Chat.Id;

    /// <summary>How many rows the chat's pages hold, service messages included.</summary>
    /// <exception cref="IOException">The row of the list does not tell, so the pages cannot be told whole.</exception>
    public int StoredMessages => Source.MessagesCount
        ?? throw new IOException($"The imported {Chat.Kind} chat '{Chat.Id}' does not tell how many messages it holds.");

    /// <summary>The chats the list names, in the order of <paramref name="chats"/>.</summary>
    public static List<ExportCorpusEntry> Of(IReadOnlyList<ExportCorpusChat> chats, DtoUserConversations conversations)
    {
        var sources = ExportCorpus.ConversationsOf(conversations).ToDictionary(item => (item.Kind, item.Id), item => item.Source);
        return
        [
            .. chats
                .Where(chat => sources.ContainsKey((chat.Kind, chat.Id)))
                .Select(chat => new ExportCorpusEntry(chat, sources[(chat.Kind, chat.Id)])),
        ];
    }

    /// <summary><see cref="Of"/> of a file whose chats are copied: each of them, and nothing else the list names.</summary>
    /// <exception cref="IOException">A chat has no row of the list or a row no chat, so a copy would lose it.</exception>
    public static List<ExportCorpusEntry> Every(IReadOnlyList<ExportCorpusChat> chats, DtoUserConversations conversations)
    {
        var entries = Of(chats, conversations);
        return entries.Count == chats.Count && entries.Count == ExportCorpus.ConversationsOf(conversations).Count()
            ? entries
            : throw new IOException("The chats of the imported export and its list of chats no longer name the same chats.");
    }

    /// <summary>The list of chats that names <paramref name="entries"/>, in their order within each kind.</summary>
    public static DtoUserConversations ConversationsOf(IReadOnlyList<ExportCorpusEntry> entries) => new()
    {
        Dialogs = [.. entries.Select(entry => entry.Source).OfType<DtoDialog>()],
        Chats = [.. entries.Select(entry => entry.Source).OfType<DtoChat>()],
        Channels = [.. entries.Select(entry => entry.Source).OfType<DtoChannel>()],
    };

    public static long PeopleMessagesOf(IReadOnlyList<ExportCorpusEntry> entries) => entries.Sum(entry => (long)(entry.Source.PeopleMessagesCount ?? 0));

    public static long MemberEventsOf(IReadOnlyList<ExportCorpusEntry> entries) => entries.Sum(entry => (long)(entry.Source.MemberEventsCount ?? 0));
}
