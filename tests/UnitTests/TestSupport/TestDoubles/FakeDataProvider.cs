using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal class FakeDataProvider : IDataProvider
{
    private int _getMessagesCountCalls;
    private int _getPhotoCalls;
    private int _getChatPhotoCalls;
    private int _getChannelPhotoCalls;

    public bool IsAuthorized { get; set; } = true;
    public ProviderCapabilities Capabilities { get; set; } = ProviderSets.AllCapabilities;
    public ProviderData Data { get; set; } = ProviderSets.AllData;
    public IReadOnlySet<DtoMediaType> MediaTypes { get; set; } = ProviderMediaTypes.Attachments;
    public ConversationKinds ConversationKinds { get; set; } = ProviderSets.AllConversationKinds;
    public string? UnattributedReactions { get; set; }
    public string? CustomReactionEmoji { get; set; } = ProviderProfile.UnnamedCustomReactionEmoji;
    public string MessengerName { get; set; } = ProviderProfile.UnnamedMessenger;
    public IReadOnlySet<string> ServiceAccountIds { get; set; } = new HashSet<string>();
    public string SourceName { get; set; } = ProviderSets.SourceName;
    public ProviderProfile Profile => new(SourceName, Capabilities, Data, MediaTypes, ConversationKinds)
    {
        UnattributedReactions = UnattributedReactions,
        CustomReactionEmoji = CustomReactionEmoji,
        MessengerName = MessengerName,
        ServiceAccountIds = ServiceAccountIds,
    };
    public int GetMessagesCountCalls => Volatile.Read(ref _getMessagesCountCalls);
    public int GetPhotoCalls => Volatile.Read(ref _getPhotoCalls);
    public int GetChatPhotoCalls => Volatile.Read(ref _getChatPhotoCalls);
    public int GetChannelPhotoCalls => Volatile.Read(ref _getChannelPhotoCalls);
    public int GetRequestedMessagesCalls { get; private set; }
    public ConcurrentQueue<DtoInputPeer> CountInputPeers { get; } = new();
    public List<MessageDownloadParameters> MessageDownloadParameters { get; } = [];
    public ConcurrentQueue<Func<DtoInputPeer, CancellationToken, Task<int>>> CountHandlers { get; } = new();
    public ConcurrentQueue<Func<DtoUser, CancellationToken, Task<byte[]>>> PhotoHandlers { get; } = new();
    public Func<DtoUser, CancellationToken, Task<byte[]>>? PhotoHandler { get; set; }
    public ConcurrentQueue<Func<DtoChat, CancellationToken, Task<byte[]>>> ChatPhotoHandlers { get; } = new();
    public ConcurrentQueue<Func<DtoChannel, CancellationToken, Task<byte[]>>> ChannelPhotoHandlers { get; } = new();
    public Func<MessageDownloadParameters, CancellationToken, Task<IReadOnlyCollection<DtoMessage>>>? RequestedMessagesHandler { get; set; }
    public int GetLastMessageContainerCalls { get; private set; }
    public Func<DtoInputPeer, CancellationToken, Task<DtoMessagesContainer>>? LastMessageContainerHandler { get; set; }
    public int GetChatRosterCalls { get; private set; }
    public List<string> ChatRosterChatIds { get; } = [];
    public Func<string, CancellationToken, Task<DtoChatRoster>>? ChatRosterHandler { get; set; }
    public int GetMessageReactorsCalls { get; private set; }
    public List<string> MessageReactorMessageIds { get; } = [];
    public Func<DtoInputPeer, string, CancellationToken, Task<IReadOnlyList<DtoMessageReactor>>>? MessageReactorsHandler { get; set; }
    public int GetMessageCountersCalls { get; private set; }
    public List<IReadOnlyList<string>> MessageCounterBatches { get; } = [];
    public Func<DtoInputPeer, IReadOnlyList<string>, CancellationToken, Task<IReadOnlyList<DtoMessageCounters>>>? MessageCountersHandler { get; set; }
    public List<IReadOnlyList<DtoMessageAuthor>> MessageAuthorBatches { get; } = [];
    public Func<IReadOnlyList<DtoMessageAuthor>, Task<IReadOnlyList<DtoUser>>>? MessageAuthorsHandler { get; set; }
    public int GetUserConversationsCalls { get; private set; }
    public Func<CancellationToken, Task<DtoUserConversations>>? UserConversationsHandler { get; set; }
    public Func<IAuthProvider?, Task<IAuthProvider?>>? NextAuthProviderHandler { get; set; }

    public Task<int> GetMessagesCount(DtoInputPeer inputPeer, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _getMessagesCountCalls);
        CountInputPeers.Enqueue(inputPeer);
        return CountHandlers.TryDequeue(out var handler)
            ? handler(inputPeer, cancellationToken)
            : Task.FromResult(0);
    }

    public Task<byte[]> GetPhoto(DtoUser user, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _getPhotoCalls);
        return PhotoHandlers.TryDequeue(out var handler)
            ? handler(user, cancellationToken)
            : PhotoHandler?.Invoke(user, cancellationToken) ?? Task.FromResult<byte[]>(null!);
    }

    public Task<byte[]> GetChatPhoto(DtoChat chat, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _getChatPhotoCalls);
        return ChatPhotoHandlers.TryDequeue(out var handler)
            ? handler(chat, cancellationToken)
            : Task.FromResult<byte[]>(null!);
    }

    public Task<byte[]> GetChannelPhoto(DtoChannel channel, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _getChannelPhotoCalls);
        return ChannelPhotoHandlers.TryDequeue(out var handler)
            ? handler(channel, cancellationToken)
            : Task.FromResult<byte[]>(null!);
    }

    public Task<IReadOnlyCollection<DtoMessage>> GetRequestedMessages(MessageDownloadParameters parameters, CancellationToken cancellationToken = default)
    {
        GetRequestedMessagesCalls++;
        MessageDownloadParameters.Add(parameters);
        return RequestedMessagesHandler?.Invoke(parameters, cancellationToken) ?? Task.FromResult<IReadOnlyCollection<DtoMessage>>([]);
    }

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken cancellationToken = default)
    {
        GetLastMessageContainerCalls++;
        CountInputPeers.Enqueue(inputPeer);
        return LastMessageContainerHandler?.Invoke(inputPeer, cancellationToken)
            ?? Task.FromResult(new DtoMessagesContainer { Count = 0, Messages = [] });
    }

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken cancellationToken = default)
    {
        var chatId = group.Id ?? string.Empty;
        GetChatRosterCalls++;
        ChatRosterChatIds.Add(chatId);
        return ChatRosterHandler?.Invoke(chatId, cancellationToken) ?? Task.FromResult(new DtoChatRoster());
    }

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default)
    {
        GetMessageReactorsCalls++;
        MessageReactorMessageIds.Add(messageId);
        return MessageReactorsHandler?.Invoke(inputPeer, messageId, cancellationToken) ?? Task.FromResult<IReadOnlyList<DtoMessageReactor>>([]);
    }

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken cancellationToken = default)
    {
        GetMessageCountersCalls++;
        MessageCounterBatches.Add(messageIds);
        return MessageCountersHandler?.Invoke(inputPeer, messageIds, cancellationToken) ?? Task.FromResult<IReadOnlyList<DtoMessageCounters>>([]);
    }

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken cancellationToken = default)
    {
        MessageAuthorBatches.Add(authors);
        return MessageAuthorsHandler?.Invoke(authors) ?? Task.FromResult<IReadOnlyList<DtoUser>>([]);
    }

    public Func<DtoInputPeer, string, byte[]>? StickerPreviewHandler { get; set; }
    public List<(DtoInputPeer Peer, string MessageId)> StickerPreviewCalls { get; } = [];
    public Func<long, string?>? StickerSetTitleHandler { get; set; }
    public List<long> StickerSetTitleCalls { get; } = [];

    public Task<byte[]> GetStickerPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default)
    {
        StickerPreviewCalls.Add((inputPeer, messageId));
        return Task.FromResult(StickerPreviewHandler?.Invoke(inputPeer, messageId) ?? []);
    }

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken cancellationToken = default)
    {
        StickerSetTitleCalls.Add(setId);
        return Task.FromResult(StickerSetTitleHandler?.Invoke(setId));
    }

    public Func<DtoInputPeer, string, byte[]>? MediaPreviewHandler { get; set; }
    public List<(DtoInputPeer Peer, string MessageId)> MediaPreviewCalls { get; } = [];

    public Task<byte[]> GetMediaPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default)
    {
        MediaPreviewCalls.Add((inputPeer, messageId));
        return Task.FromResult(MediaPreviewHandler?.Invoke(inputPeer, messageId) ?? []);
    }

    public Task<IAuthProvider?> GetNextAuthProvider(IAuthProvider? currentProvider, CancellationToken cancellationToken = default) =>
        NextAuthProviderHandler?.Invoke(currentProvider) ?? throw new InvalidOperationException("Configure NextAuthProviderHandler before requesting authentication.");
    public Task<DtoUserConversations> GetUserConversations(CancellationToken cancellationToken = default)
    {
        GetUserConversationsCalls++;
        return UserConversationsHandler?.Invoke(cancellationToken) ?? throw new InvalidOperationException("Configure UserConversationsHandler before requesting conversations.");
    }

    public Func<CancellationToken, Task<DtoUser>>? UserInfoHandler { get; set; }

    public Task<DtoUser> GetUserInfo(CancellationToken cancellationToken = default) =>
        UserInfoHandler?.Invoke(cancellationToken) ?? throw new NotSupportedException("This test provider has no user info.");
}
