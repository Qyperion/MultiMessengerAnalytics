using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;

internal sealed class FakeTelegramApiClient : ITelegramApiClient, IDisposable
{
    public CodeDelivery? SentDelivery { get; init; }
    public CodeDelivery? ResentDelivery { get; init; }
    public string ResendCodePhone { get; private set; } = string.Empty;
    public CancellationToken ResendCodeToken { get; private set; }
    public List<string> Calls { get; } = [];
    public bool IsAuthorized { get; init; }
    public string SendCodePhone { get; private set; } = string.Empty;
    public CancellationToken SendCodeToken { get; private set; }
    public string AcceptedPhone { get; private set; } = string.Empty;
    public string AcceptedCode { get; private set; } = string.Empty;
    public CancellationToken AcceptCodeToken { get; private set; }
    public Exception? AcceptCodeException { get; init; }
    public DtoUser AcceptCodeUser { get; init; } = new() { Id = "1" };
    public string AcceptedPassword { get; private set; } = string.Empty;
    public CancellationToken AcceptPasswordToken { get; private set; }
    public Exception? AcceptPasswordException { get; init; }
    public DtoUser AcceptPasswordUser { get; init; } = new() { Id = "1" };
    public DtoUser UserInfo { get; init; } = new() { Id = "1" };
    public CancellationToken GetUserInfoToken { get; private set; }
    public DtoUser UserInfoById { get; init; } = new() { Id = "1" };
    public long GetUserInfoByIdUserId { get; private set; }
    public long GetUserInfoByIdAccessHash { get; private set; }
    public CancellationToken GetUserInfoByIdToken { get; private set; }
    public DtoUserConversations Conversations { get; init; } = new();
    public Func<Task<DtoUserConversations>>? OnGetUserConversations { get; init; }
    public CancellationToken GetUserConversationsToken { get; private set; }
    public DtoUser? GetPhotoUser { get; private set; }
    public byte[] PhotoBytes { get; init; } = [];
    public CancellationToken GetPhotoToken { get; private set; }
    public IReadOnlyCollection<DtoMessage> NewMessages { get; init; } = [];
    public DtoInputPeer? NewMessagesInputPeer { get; private set; }
    public string NewMessagesLastMessageId { get; private set; } = string.Empty;
    public int NewMessagesOffset { get; private set; }
    public int NewMessagesMinId { get; private set; }
    public CancellationToken NewMessagesToken { get; private set; }
    public DtoMessagesContainer LastMessageContainer { get; init; } = new() { Messages = [] };
    public DtoInputPeer? LastMessageInputPeer { get; private set; }
    public CancellationToken LastMessageToken { get; private set; }
    public DtoChatRoster ChatRoster { get; init; } = new();
    public DtoInputPeer? GetChatRosterGroup { get; private set; }
    public CancellationToken GetChatRosterToken { get; private set; }
    public IReadOnlyList<DtoMessageReactor> MessageReactors { get; init; } = [];
    public DtoInputPeer? MessageReactorsInputPeer { get; private set; }
    public string MessageReactorsMessageId { get; private set; } = string.Empty;
    public CancellationToken MessageReactorsToken { get; private set; }
    public int DisposeCount { get; private set; }

    /// <summary>Thrown by every call that reads data; the sign-in calls go on as set.</summary>
    public Exception? DataCallException { get; init; }

    /// <summary>Thrown once, by the next call that reads data.</summary>
    public Exception? NextDataCallException { get; set; }

    private void ThrowIfDataCallFails()
    {
        if (NextDataCallException is { } next)
        {
            NextDataCallException = null;
            throw next;
        }

        if (DataCallException is not null)
            throw DataCallException;
    }

    public Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(ITelegramApiClient.SendCode));
        SendCodePhone = mobilePhone;
        SendCodeToken = cancellationToken;
        return Task.FromResult(SentDelivery);
    }

    public Task<CodeDelivery?> ResendCode(string mobilePhone, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(ITelegramApiClient.ResendCode));
        ResendCodePhone = mobilePhone;
        ResendCodeToken = cancellationToken;
        return Task.FromResult(ResentDelivery);
    }

    public Task<DtoUser?> AcceptCode(
        string phoneNumber,
        string? receivedCode,
        CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(ITelegramApiClient.AcceptCode));
        AcceptedPhone = phoneNumber;
        AcceptedCode = receivedCode ?? string.Empty;
        AcceptCodeToken = cancellationToken;

        if (AcceptCodeException is not null)
            throw AcceptCodeException;

        return Task.FromResult<DtoUser?>(AcceptCodeUser);
    }

    public Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken = default)
    {
        Calls.Add(nameof(ITelegramApiClient.AcceptPassword));
        AcceptedPassword = password ?? string.Empty;
        AcceptPasswordToken = cancellationToken;

        if (AcceptPasswordException is not null)
            throw AcceptPasswordException;

        return Task.FromResult<DtoUser?>(AcceptPasswordUser);
    }

    public Task<DtoUser?> GetUserInfo(CancellationToken token)
    {
        ThrowIfDataCallFails();
        Calls.Add(nameof(ITelegramApiClient.GetUserInfo));
        GetUserInfoToken = token;
        return Task.FromResult<DtoUser?>(UserInfo);
    }

    public Task<DtoUser?> GetUserInfo(long userId, long accessHash, CancellationToken token)
    {
        ThrowIfDataCallFails();
        GetUserInfoByIdUserId = userId;
        GetUserInfoByIdAccessHash = accessHash;
        GetUserInfoByIdToken = token;
        return Task.FromResult<DtoUser?>(UserInfoById);
    }

    public Task<DtoUserConversations> GetUserConversations(CancellationToken token)
    {
        ThrowIfDataCallFails();
        Calls.Add(nameof(ITelegramApiClient.GetUserConversations));
        GetUserConversationsToken = token;
        return OnGetUserConversations?.Invoke() ?? Task.FromResult(Conversations);
    }

    public Task<byte[]?> GetPhotoBytes(DtoUser? user, CancellationToken token)
    {
        ThrowIfDataCallFails();
        GetPhotoUser = user;
        GetPhotoToken = token;
        return Task.FromResult<byte[]?>(PhotoBytes);
    }

    public DtoChat? GetChatPhotoChat { get; private set; }
    public byte[] ChatPhotoBytes { get; init; } = [];
    public CancellationToken GetChatPhotoToken { get; private set; }

    public Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token)
    {
        ThrowIfDataCallFails();
        GetChatPhotoChat = chat;
        GetChatPhotoToken = token;
        return Task.FromResult<byte[]?>(ChatPhotoBytes);
    }

    public DtoChannel? GetChannelPhotoChannel { get; private set; }
    public byte[] ChannelPhotoBytes { get; init; } = [];
    public CancellationToken GetChannelPhotoToken { get; private set; }

    public Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token)
    {
        ThrowIfDataCallFails();
        GetChannelPhotoChannel = channel;
        GetChannelPhotoToken = token;
        return Task.FromResult<byte[]?>(ChannelPhotoBytes);
    }

    public Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(
        DtoInputPeer inputPeer,
        string? lastMessageId,
        int offset,
        int minId,
        CancellationToken token)
    {
        ThrowIfDataCallFails();
        Calls.Add(nameof(ITelegramApiClient.GetHistoryPage));
        NewMessagesInputPeer = inputPeer;
        NewMessagesLastMessageId = lastMessageId ?? string.Empty;
        NewMessagesOffset = offset;
        NewMessagesMinId = minId;
        NewMessagesToken = token;
        return Task.FromResult(NewMessages);
    }

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token)
    {
        ThrowIfDataCallFails();
        LastMessageInputPeer = inputPeer;
        LastMessageToken = token;
        return Task.FromResult(LastMessageContainer);
    }

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken token)
    {
        ThrowIfDataCallFails();
        GetChatRosterGroup = group;
        GetChatRosterToken = token;
        return Task.FromResult(ChatRoster);
    }

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token)
    {
        ThrowIfDataCallFails();
        Calls.Add(nameof(ITelegramApiClient.GetMessageReactors));
        MessageReactorsInputPeer = inputPeer;
        MessageReactorsMessageId = messageId;
        MessageReactorsToken = token;
        return Task.FromResult(MessageReactors);
    }

    public IReadOnlyList<DtoUser> MessageAuthors { get; init; } = [];
    public IReadOnlyList<DtoMessageAuthor> MessageAuthorsAsked { get; private set; } = [];
    public CancellationToken MessageAuthorsToken { get; private set; }

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token)
    {
        ThrowIfDataCallFails();
        Calls.Add(nameof(ITelegramApiClient.GetMessageAuthors));
        MessageAuthorsAsked = authors;
        MessageAuthorsToken = token;
        return Task.FromResult(MessageAuthors);
    }

    public IReadOnlyList<DtoMessageCounters> MessageCounters { get; init; } = [];
    public DtoInputPeer? MessageCountersInputPeer { get; private set; }
    public IReadOnlyList<string> MessageCountersMessageIds { get; private set; } = [];
    public CancellationToken MessageCountersToken { get; private set; }

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token)
    {
        ThrowIfDataCallFails();
        Calls.Add(nameof(ITelegramApiClient.GetMessageCounters));
        MessageCountersInputPeer = inputPeer;
        MessageCountersMessageIds = messageIds;
        MessageCountersToken = token;
        return Task.FromResult(MessageCounters);
    }

    public Task<byte[]?> GetStickerPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
    {
        ThrowIfDataCallFails();
        return Task.FromResult<byte[]?>(null);
    }

    public Task<byte[]?> GetMediaPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
    {
        ThrowIfDataCallFails();
        return Task.FromResult<byte[]?>(null);
    }

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken token)
    {
        ThrowIfDataCallFails();
        return Task.FromResult<string?>(null);
    }

    public void Dispose()
    {
        DisposeCount++;
    }
}
