using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

public interface ITelegramApiClient
{
    bool IsAuthorized { get; }
    Task<DtoUser?> GetUserInfo(CancellationToken token);
    Task<DtoUser?> GetUserInfo(long userId, long accessHash, CancellationToken token);
    Task<DtoUserConversations> GetUserConversations(CancellationToken token);
    Task<byte[]?> GetPhotoBytes(DtoUser? user, CancellationToken token);
    Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token);
    Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token);
    Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(DtoInputPeer inputPeer, string? lastMessageId, int offset, int minId, CancellationToken token);
    Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token);
    Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token);
    Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token);
    Task<byte[]?> GetStickerPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token);
    Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken token);
    Task<byte[]?> GetMediaPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token);
    Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token);
    Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken token);
    Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken = default);
    Task<CodeDelivery?> ResendCode(string mobilePhone, CancellationToken cancellationToken = default);
    Task<DtoUser?> AcceptCode(string phoneNumber, string? receivedCode, CancellationToken cancellationToken = default);
    Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken = default);
}
