using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

using Serilog;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramApiClient : ITelegramApiClient, IDisposable
{
    // The most channels.getParticipants gives at once, above the size of any group the app analyzes.
    private const int SupergroupRosterPageSize = 200;

    private readonly Client _client;
    private readonly WTelegramPeerCache _peers = new();
    private readonly WTelegramSupergroups _supergroups;
    private readonly WTelegramPhotoDownloader _photos;
    private readonly WTelegramMessageReader _messages;
    private readonly WTelegramStickerReader _stickers;
    private readonly WTelegramMediaPreviewReader _mediaPreviews;
    private readonly WTelegramSignIn _signIn;
    private readonly WTelegramConnection _connection;
    private bool _isDisposed;

    public WTelegramApiClient(Client client)
    {
        ArgumentNullException.ThrowIfNull(client);

        _client = client;
        _photos = new WTelegramPhotoDownloader(_client, _peers);
        _supergroups = new WTelegramSupergroups(_client, _peers);
        _messages = new WTelegramMessageReader(_client, _peers, _supergroups);
        _stickers = new WTelegramStickerReader(_client, _messages);
        _mediaPreviews = new WTelegramMediaPreviewReader(_client, _messages);
        _signIn = new WTelegramSignIn(_client);
        _connection = new WTelegramConnection(_client);
    }

    public bool IsAuthorized => _client.User is not null;

    public Task ReopenIfLostAsync(CancellationToken token) => _connection.ReopenIfLostAsync(token);

    public async Task<DtoUser?> GetUserInfo(CancellationToken token)
    {
        var fullUser = await _client.Users_GetFullUser(new InputUserSelf()).ConfigureAwait(false);
        _peers.Remember(fullUser);

        return fullUser.users.TryGetValue(fullUser.full_user.id, out var user)
            ? user.ToDtoUser()
            : _client.User?.ToDtoUser();
    }

    public async Task<DtoUser?> GetUserInfo(long userId, long accessHash, CancellationToken token)
    {
        var inputUser = new InputUser(userId, accessHash);
        var fullUser = await _client.Users_GetFullUser(inputUser).ConfigureAwait(false);
        _peers.Remember(fullUser);

        return fullUser.users.TryGetValue(fullUser.full_user.id, out var user)
            ? user.ToDtoUser()
            : null;
    }

    public async Task<DtoUserConversations> GetUserConversations(CancellationToken token)
    {
        var dialogs = await _client.Messages_GetAllDialogs().ConfigureAwait(false);
        _peers.Remember(dialogs);
        await _supergroups.FillMissingSizesAsync(dialogs, token).ConfigureAwait(false);

        return dialogs.ToDto();
    }

    public async Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken token)
    {
        switch (group.ToInputPeer())
        {
            case InputPeerChat { chat_id: var chatId }:
                var fullChat = await _client.Messages_GetFullChat(chatId).ConfigureAwait(false);
                _peers.Remember(fullChat);
                return RosterOf(fullChat.users, fullChat.full_chat.ToDtoParticipants());

            case InputPeerChannel supergroup:
                return await GetSupergroupRoster(supergroup).ConfigureAwait(false);

            default:
                throw new ArgumentException("Not a group", nameof(group));
        }
    }

    private async Task<DtoChatRoster> GetSupergroupRoster(InputPeerChannel supergroup)
    {
        try
        {
            var members = await _client.Channels_GetParticipants(
                supergroup, new ChannelParticipantsRecent(), offset: 0, limit: SupergroupRosterPageSize, hash: 0).ConfigureAwait(false);
            _peers.Remember(members);
            return RosterOf(members.users, members.ToDtoParticipants());
        }
        // A group that hides its members answers its admins alone.
        catch (RpcException refusal) when (refusal.Code is 400 or 403)
        {
            Log.Information("Supergroup {ChannelId} refused its participant list ({Reason}); roster metadata unavailable.",
                supergroup.channel_id, refusal.Message);
            return new DtoChatRoster();
        }
    }

    private static DtoChatRoster RosterOf(Dictionary<long, User> users, IReadOnlyList<DtoChatParticipant> participants) => new()
    {
        Users = users.Values.Select(user => user.ToGroupPerson()).OfType<DtoUser>().ToList(),
        Participants = participants,
    };

    public Task<byte[]?> GetPhotoBytes(DtoUser? user, CancellationToken token) => _photos.GetUserPhotoBytes(user, token);

    public Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token) => _photos.GetChatPhotoBytes(chat, token);

    public Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token) =>
        _photos.GetChannelPhotoBytes(channel, token);

    public Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(
        DtoInputPeer inputPeer, string? lastMessageId, int offset, int minId, CancellationToken token) =>
        _messages.GetHistoryPage(inputPeer, lastMessageId, offset, minId, token);

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token) =>
        _messages.GetMessageReactors(inputPeer, messageId, token);

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(
        DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token) =>
        _messages.GetMessageCounters(inputPeer, messageIds, token);

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(
        DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token) =>
        _messages.GetMessageAuthors(inputPeer, authors, token);

    public Task<byte[]?> GetStickerPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token) =>
        _stickers.GetPreviewBytes(inputPeer, messageId, token);

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken token) =>
        _stickers.GetSetTitle(setId, accessHash);

    public Task<byte[]?> GetMediaPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token) =>
        _mediaPreviews.GetPreviewBytes(inputPeer, messageId, token);

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token) =>
        _messages.GetLastMessageContainer(inputPeer, token);

    public Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken = default) =>
        _signIn.SendCode(mobilePhone, cancellationToken);

    public Task<CodeDelivery?> ResendCode(string mobilePhone, CancellationToken cancellationToken = default) =>
        _signIn.ResendCode(cancellationToken);

    public Task<DtoUser?> AcceptCode(string phoneNumber, string? receivedCode, CancellationToken cancellationToken = default) =>
        _signIn.AcceptCode(receivedCode, cancellationToken);

    public Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken = default) =>
        _signIn.AcceptPassword(password, cancellationToken);

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _signIn.Dispose();
        _connection.Dispose();
        _client.Dispose();
        _isDisposed = true;
    }
}
