using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

/// <summary>Sends every call over an open connection. A sign-in step too: the connection may drop while the user looks for
/// the code, and the login goes on over a new one.</summary>
/// <param name="reopenIfLost">Fails when the connection is lost and cannot be opened.</param>
public sealed class ReconnectingTelegramApiClient(ITelegramApiClient inner, Func<CancellationToken, Task> reopenIfLost)
    : TelegramApiClientDecorator(inner), ITelegramApiClient
{
    public Task<DtoUser?> GetUserInfo(CancellationToken token)
        => OverOpenConnection(t => Inner.GetUserInfo(t), token);

    public Task<DtoUser?> GetUserInfo(long userId, long accessHash, CancellationToken token)
        => OverOpenConnection(t => Inner.GetUserInfo(userId, accessHash, t), token);

    public Task<DtoUserConversations> GetUserConversations(CancellationToken token)
        => OverOpenConnection(t => Inner.GetUserConversations(t), token);

    public Task<byte[]?> GetPhotoBytes(DtoUser? user, CancellationToken token)
        => OverOpenConnection(t => Inner.GetPhotoBytes(user, t), token);

    public Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token)
        => OverOpenConnection(t => Inner.GetChatPhotoBytes(chat, t), token);

    public Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token)
        => OverOpenConnection(t => Inner.GetChannelPhotoBytes(channel, t), token);

    public Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(DtoInputPeer inputPeer, string? lastMessageId, int offset, int minId, CancellationToken token)
        => OverOpenConnection(t => Inner.GetHistoryPage(inputPeer, lastMessageId, offset, minId, t), token);

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => OverOpenConnection(t => Inner.GetMessageReactors(inputPeer, messageId, t), token);

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token)
        => OverOpenConnection(t => Inner.GetMessageCounters(inputPeer, messageIds, t), token);

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token)
        => OverOpenConnection(t => Inner.GetMessageAuthors(inputPeer, authors, t), token);

    public Task<byte[]?> GetStickerPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => OverOpenConnection(t => Inner.GetStickerPreviewBytes(inputPeer, messageId, t), token);

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken token)
        => OverOpenConnection(t => Inner.GetStickerSetTitle(setId, accessHash, t), token);

    public Task<byte[]?> GetMediaPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => OverOpenConnection(t => Inner.GetMediaPreviewBytes(inputPeer, messageId, t), token);

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token)
        => OverOpenConnection(t => Inner.GetLastMessageContainer(inputPeer, t), token);

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken token)
        => OverOpenConnection(t => Inner.GetChatRoster(group, t), token);

    public Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => OverOpenConnection(t => Inner.SendCode(mobilePhone, t), cancellationToken);

    public Task<CodeDelivery?> ResendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => OverOpenConnection(t => Inner.ResendCode(mobilePhone, t), cancellationToken);

    public Task<DtoUser?> AcceptCode(string phoneNumber, string? receivedCode, CancellationToken cancellationToken = default)
        => OverOpenConnection(t => Inner.AcceptCode(phoneNumber, receivedCode, t), cancellationToken);

    public Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken = default)
        => OverOpenConnection(t => Inner.AcceptPassword(password, t), cancellationToken);

    private async Task<T> OverOpenConnection<T>(Func<CancellationToken, Task<T>> call, CancellationToken token)
    {
        await reopenIfLost(token).ConfigureAwait(false);
        return await call(token).ConfigureAwait(false);
    }
}
