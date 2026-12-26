using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>What the app reads an account through, live or imported. Loading counts on more than the signatures
/// say.</summary>
/// <remarks>
/// A message's id is a decimal integer that grows with time within its chat: loading compares ids as numbers to find
/// the newest message it keeps and to ask for those after it. A source with no ids of its own makes such ids up.
/// What only some providers can be asked for — photos, who reacted, post counters — is a method of every provider:
/// it is called only where the <see cref="Profile"/> lists its flag, and a provider without the flag answers with
/// nothing, because a failure would stop the load.
/// </remarks>
public interface IDataProvider
{
    bool IsAuthorized { get; }
    ProviderProfile Profile { get; }
    Task<IAuthProvider?> GetNextAuthProvider(IAuthProvider? currentProvider, CancellationToken cancellationToken = default);

    Task<DtoUserConversations> GetUserConversations(CancellationToken cancellationToken = default);
    Task<DtoUser> GetUserInfo(CancellationToken cancellationToken = default);

    /// <summary>Asked only where the profile lists <see cref="ProviderCapabilities.Photos"/>; no bytes otherwise.</summary>
    Task<byte[]> GetPhoto(DtoUser user, CancellationToken cancellationToken = default);

    /// <inheritdoc cref="GetPhoto"/>
    Task<byte[]> GetChatPhoto(DtoChat chat, CancellationToken cancellationToken = default);

    /// <summary>Not folded into <see cref="GetChatPhoto"/>: the channel peer carries its own access hash. Asked under
    /// the same flag.</summary>
    Task<byte[]> GetChannelPhoto(DtoChannel channel, CancellationToken cancellationToken = default);

    Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken cancellationToken = default);

    Task<int> GetMessagesCount(DtoInputPeer inputPeer, CancellationToken cancellationToken = default);

    /// <summary>How many messages the chat holds, with its newest one: the id loading counts the pages down from.</summary>
    Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken cancellationToken = default);

    /// <summary>One page of a chat: of the messages not above <see cref="MessageDownloadParameters.LastMessageId"/>
    /// and above <see cref="MessageDownloadParameters.MinMessageId"/>, at most
    /// <see cref="ProviderLimits.MessagePageSize"/>, counted <see cref="MessageDownloadParameters.Offset"/> down from the
    /// newest. Loading asks for page n at an offset of n pages and takes a page of new messages shorter than that size
    /// for the last, so every page before the last is full; it sorts what it gets, so the order within a page is not
    /// counted on.</summary>
    Task<IReadOnlyCollection<DtoMessage>> GetRequestedMessages(MessageDownloadParameters parameters, CancellationToken cancellationToken = default);

    /// <summary>Attributable reactors only: partial by nature (see <see cref="DtoReaction.ReactorUserIds"/>). Asked only
    /// where the profile lists <see cref="ProviderCapabilities.ReactorLookup"/>; none otherwise.</summary>
    Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default);

    /// <summary>At most <see cref="ProviderLimits.MessageCountersBatchSize"/> ids per call; a counter the server omits
    /// is null. Asked only where the profile lists <see cref="ProviderData.PostCounters"/>; none otherwise.</summary>
    Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken cancellationToken = default);

    /// <summary>The people the given messages show — who wrote one, or whom a service line names —, at most
    /// <see cref="ProviderLimits.MessageAuthorsBatchSize"/> per call; a deleted account goes by
    /// <see cref="DtoUser.DeletedAccountName"/>, and one the source cannot name is left out. Asked only where the profile lists <see cref="ProviderCapabilities.AuthorLookup"/>; none otherwise.</summary>
    Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken cancellationToken = default);

    /// <summary>A small picture of the sticker the message holds, read anew from the message. Asked only where the
    /// profile lists <see cref="ProviderCapabilities.StickerPictures"/>; no bytes otherwise.</summary>
    Task<byte[]> GetStickerPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default);

    /// <summary>The title of the sticker pack a message names; null where it has none to give. Asked only where the
    /// profile lists <see cref="ProviderCapabilities.StickerPictures"/>.</summary>
    Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken cancellationToken = default);

    /// <summary>A small picture of the photo, video, GIF or round video the message holds, read anew from the message;
    /// no bytes for a message without one. Asked only where the profile lists
    /// <see cref="ProviderCapabilities.MediaPictures"/>; no bytes otherwise.</summary>
    Task<byte[]> GetMediaPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default);
}
