using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

public sealed class FloodCooldownTelegramApiClient(ITelegramApiClient inner) : TelegramApiClientDecorator(inner), ITelegramApiClient
{
    // Includes the full-user lookup that only resolves a photo location and the stickers a page shows, so pictures never
    // stall message counts.
    private readonly FloodWaitCoordinator _photoCooldown = new();
    private readonly FloodWaitCoordinator _mainCooldown = new();

    public Task<DtoUser?> GetUserInfo(CancellationToken token)
        => Guard(_mainCooldown, t => Inner.GetUserInfo(t), token);

    public Task<DtoUser?> GetUserInfo(long userId, long accessHash, CancellationToken token)
        => Guard(_photoCooldown, t => Inner.GetUserInfo(userId, accessHash, t), token);

    public Task<DtoUserConversations> GetUserConversations(CancellationToken token)
        => Guard(_mainCooldown, t => Inner.GetUserConversations(t), token);

    public Task<byte[]?> GetPhotoBytes(DtoUser? user, CancellationToken token)
        => Guard(_photoCooldown, t => Inner.GetPhotoBytes(user, t), token);

    public Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token)
        => Guard(_photoCooldown, t => Inner.GetChatPhotoBytes(chat, t), token);

    public Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token)
        => Guard(_photoCooldown, t => Inner.GetChannelPhotoBytes(channel, t), token);

    public Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(DtoInputPeer inputPeer, string? lastMessageId, int offset, int minId, CancellationToken token)
        => Guard(_mainCooldown, t => Inner.GetHistoryPage(inputPeer, lastMessageId, offset, minId, t), token);

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Guard(_mainCooldown, t => Inner.GetMessageReactors(inputPeer, messageId, t), token);

    // Neither waits nor makes others wait: a refused refresh only leaves older counters, while a shared cooldown would hold
    // the next chat's messages for a minute.
    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token)
        => Inner.GetMessageCounters(inputPeer, messageIds, token);

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token)
        => Guard(_mainCooldown, t => Inner.GetMessageAuthors(inputPeer, authors, t), token);

    public Task<byte[]?> GetStickerPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Guard(_photoCooldown, t => Inner.GetStickerPreviewBytes(inputPeer, messageId, t), token);

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken token)
        => Guard(_photoCooldown, t => Inner.GetStickerSetTitle(setId, accessHash, t), token);

    public Task<byte[]?> GetMediaPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Guard(_photoCooldown, t => Inner.GetMediaPreviewBytes(inputPeer, messageId, t), token);

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token)
        => Guard(_mainCooldown, t => Inner.GetLastMessageContainer(inputPeer, t), token);

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken token)
        => Guard(_mainCooldown, t => Inner.GetChatRoster(group, t), token);

    public Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => Guard(_mainCooldown, t => Inner.SendCode(mobilePhone, t), cancellationToken);

    public Task<CodeDelivery?> ResendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => Guard(_mainCooldown, t => Inner.ResendCode(mobilePhone, t), cancellationToken);

    public Task<DtoUser?> AcceptCode(string phoneNumber, string? receivedCode, CancellationToken cancellationToken = default)
        => Guard(_mainCooldown, t => Inner.AcceptCode(phoneNumber, receivedCode, t), cancellationToken);

    public Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken = default)
        => Guard(_mainCooldown, t => Inner.AcceptPassword(password, t), cancellationToken);

    private static async Task<T> Guard<T>(FloodWaitCoordinator cooldown, Func<CancellationToken, Task<T>> call, CancellationToken token)
    {
        await cooldown.WaitAsync(token).ConfigureAwait(false);

        // WaitAsync without a cooldown returns at once, even for a request already given up.
        token.ThrowIfCancellationRequested();
        try
        {
            return await call(token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            var floodSeconds = TelegramErrorClassifier.FloodWaitSecondsOrNull(ex);
            if (floodSeconds is > 0)
                cooldown.RegisterFlood(floodSeconds.Value);
            throw;
        }
    }
}
