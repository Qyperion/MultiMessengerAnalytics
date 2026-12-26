using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

public static class CacheConstants
{
    public const string AuthStoreName = "Auth";
    public const string BasicUserInfoStoreName = "BasicUserInfo";
    public const string ConversationsListStoreName = "ConversationsList";

    // The one record of each of these stores, named after the step that first wrote it: a stored key never changes.
    public const string BasicUserInfoEntryId = "MyUserInfoStep";
    public const string ConversationsListEntryId = "MyConversationsStep";

    public const string PhotosStoreName = "Photos";
    public const string MessagesCountStoreName = "MessagesCount";
    public const string MessagesStoreName = "Messages";

    // Chat ids are a different id space than the user ids above, so groups get their own stores.
    public const string GroupPhotosStoreName = "GroupPhotos";
    public const string GroupMessagesCountStoreName = "GroupMessagesCount";
    public const string GroupMessagesStoreName = "GroupMessages";
    public const string GroupMessagesMetaStoreName = "GroupMessagesMeta";

    // A basic group and a broadcast channel can share a raw numeric id, and every message cache keys by that id, so
    // each channel cache lives in its own store.
    public const string ChannelPhotosStoreName = "ChannelPhotos";
    public const string ChannelMessagesCountStoreName = "ChannelMessagesCount";
    public const string ChannelMessagesStoreName = "ChannelMessages";
    public const string ChannelMessagesMetaStoreName = "ChannelMessagesMeta";

    public const string ChannelCountersMetaStoreName = "ChannelCountersMeta";

    // Sticker pictures and pack titles as the provider drew and named them, by sticker and pack id: kept with the photos.
    public const string StickersStoreName = "Stickers";

    // Small pictures of messages' photos and videos, by conversation and message: kept with the photos.
    public const string MediaPreviewsStoreName = "MediaPreviews";

    // How many chunks form the cached base, so a refresh reloads exactly those and appends only newer messages.
    public const string MessagesMetaStoreName = "MessagesMeta";

    public const string DialogSummariesStoreName = "DialogSummaries";
    public const string GroupSummariesStoreName = "GroupSummaries";

    public const string GlobalSelectionStoreName = "GlobalSelection";

    // Chats a Global run found without a message of a person: apart from the summaries, which the merge reads all of.
    public const string EmptyChatsStoreName = "EmptyChats";

    // The only copy of what a provider imported from a file: gone with the session, but no cache clearing touches it.
    public const string ProviderCorpusStoreName = "ProviderCorpus";

    // Purge-on-session-delete relies on this list; a reflection test guards that it covers every store.
    public static readonly string[] AllStoreNames =
    [
        AuthStoreName,
        BasicUserInfoStoreName,
        ConversationsListStoreName,
        PhotosStoreName,
        MessagesCountStoreName,
        MessagesStoreName,
        MessagesMetaStoreName,
        GroupPhotosStoreName,
        GroupMessagesCountStoreName,
        GroupMessagesStoreName,
        GroupMessagesMetaStoreName,
        ChannelPhotosStoreName,
        ChannelMessagesCountStoreName,
        ChannelMessagesStoreName,
        ChannelMessagesMetaStoreName,
        ChannelCountersMetaStoreName,
        StickersStoreName,
        MediaPreviewsStoreName,
        DialogSummariesStoreName,
        GroupSummariesStoreName,
        GlobalSelectionStoreName,
        EmptyChatsStoreName,
        ProviderCorpusStoreName,
    ];

    public static readonly (DialogKind Kind, string StoreName)[] SummaryStores =
    [
        (DialogKind.Private, DialogSummariesStoreName),
        (DialogKind.Group, GroupSummariesStoreName),
    ];

    public static string SummaryStoreOf(DialogKind kind)
    {
        foreach (var store in SummaryStores)
        {
            if (store.Kind == kind)
                return store.StoreName;
        }

        throw new ArgumentOutOfRangeException(nameof(kind), kind, "No summary store for this dialog kind.");
    }

    // One store for both kinds, so the key names the kind: a private chat and a group may share a raw id.
    public static string EmptyChatKey(DialogKind kind, string dialogId) => $"{kind}:{dialogId}";
}
