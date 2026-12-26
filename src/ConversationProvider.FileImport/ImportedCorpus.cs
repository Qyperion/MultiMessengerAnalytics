using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>A committed corpus as the provider serves it: where each chat's rows are and how many it holds.</summary>
internal sealed class ImportedCorpus
{
    private readonly Dictionary<(ConversationKind Kind, string Id), ImportedConversation> _conversations = [];
    private readonly string _ownerlessName;

    /// <param name="ownerlessName">The account name of an export that does not tell which author is its owner, unless it
    /// is one group's or channel's.</param>
    public ImportedCorpus(ExportCorpus corpus, string ownerlessName)
    {
        Committed = corpus;
        var keys = corpus.Chats.ToDictionary(chat => (chat.Kind, chat.Id), chat => chat.Key);
        foreach (var (kind, id, source) in ExportCorpus.ConversationsOf(corpus.Conversations))
        {
            _conversations[(kind, id)] = new ImportedConversation(
                keys[(kind, id)],
                source.MessagesCount ?? 0,
                ExportMessageNumbers.Of(source.LastMessageId) ?? long.MaxValue);
        }

        _ownerlessName = OwnerlessNameOf(corpus.Conversations, ownerlessName);
        BotIds = corpus.Conversations.Dialogs
            .Select(dialog => dialog.Recipient)
            .OfType<DtoUser>()
            .Where(recipient => recipient.IsBot)
            .Select(bot => bot.Id.Id)
            .ToHashSet(StringComparer.Ordinal);
    }

    public ExportCorpus Committed { get; }

    public ExportCorpusMeta Meta => Committed.Meta;

    /// <summary>The bots the account has a chat with.</summary>
    public IReadOnlySet<string> BotIds { get; }

    /// <summary>A user with no id, named as the account is: no author is the account's own.</summary>
    public DtoUser NoOwner => new() { Id = string.Empty, FirstName = _ownerlessName, UserName = string.Empty };

    public ImportedConversation? Find(DtoInputPeer? inputPeer) =>
        inputPeer?.Id is { } id ? Find(ExportCorpusKeys.KindOf(inputPeer.PeerType), id) : null;

    public ImportedConversation? Find(ConversationKind kind, string id) => _conversations.GetValueOrDefault((kind, id));

    // One group's or channel's title, when that is all the export holds.
    private static string OwnerlessNameOf(DtoUserConversations conversations, string ownerlessName)
    {
        string[] titles = [.. conversations.Chats.Select(chat => chat.Title), .. conversations.Channels.Select(channel => channel.Title)];
        return conversations.Dialogs.Count == 0 && titles is [{ Length: > 0 } title] ? title : ownerlessName;
    }
}

internal sealed record ImportedConversation(ExportCorpusChatKey Key, int MessagesCount, long NewestMessageNumber);
