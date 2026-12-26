using System.Collections.Frozen;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

/// <summary>The names of the format the reader knows, read or deliberately passed over; anything else is reported as
/// new.</summary>
internal static class SignalKeys
{
    public const string Account = "account";
    public const string Recipient = "recipient";
    public const string Chat = "chat";
    public const string ChatItem = "chatItem";

    public const string Contact = "contact";
    public const string Self = "self";
    public const string Group = "group";
    public const string ReleaseNotes = "releaseNotes";

    public const string StandardMessage = "standardMessage";
    public const string ContactMessage = "contactMessage";
    public const string StickerMessage = "stickerMessage";
    public const string RemoteDeletedMessage = "remoteDeletedMessage";
    public const string AdminDeletedMessage = "adminDeletedMessage";
    public const string UpdateMessage = "updateMessage";
    public const string PaymentNotification = "paymentNotification";
    public const string GiftBadge = "giftBadge";
    public const string ViewOnceMessage = "viewOnceMessage";
    public const string DirectStoryReplyMessage = "directStoryReplyMessage";
    public const string Poll = "poll";

    public const string IndividualCall = "individualCall";
    public const string GroupCall = "groupCall";
    public const string GroupChange = "groupChange";
    public const string PinMessage = "pinMessage";

    /// <summary>The kinds of record; <c>stickerPack</c> is what <c>installedStickerPack</c> was called before libsignal
    /// 0.104.</summary>
    public static readonly FrozenSet<string> Frames = FrozenSet.Create(
        StringComparer.Ordinal,
        Account, Recipient, Chat, ChatItem, "installedStickerPack", "stickerPack", "hiddenStickerPack", "favoriteStickerList",
        "adHocCall", "notificationProfile", "chatFolder");

    /// <summary>What a recipient is, besides its id; only a contact, the account itself, a group and the release notes
    /// can be a chat.</summary>
    public static readonly FrozenSet<string> RecipientKinds = FrozenSet.Create(
        StringComparer.Ordinal, Contact, Self, Group, ReleaseNotes, "distributionList", "callLink");

    /// <summary>Of a chat item, besides the one key of what it holds.</summary>
    public static readonly FrozenSet<string> ChatItemFields = FrozenSet.Create(
        StringComparer.Ordinal,
        "chatId", "authorId", "dateSent", "expireStartDate", "expiresInMs", "revisions", "sms", "incoming", "outgoing",
        "directionless", "pinDetails");

    public static readonly FrozenSet<string> ChatItemKinds = FrozenSet.Create(
        StringComparer.Ordinal,
        StandardMessage, ContactMessage, StickerMessage, RemoteDeletedMessage, AdminDeletedMessage, UpdateMessage,
        PaymentNotification, GiftBadge, ViewOnceMessage, DirectStoryReplyMessage, Poll);

    public static readonly FrozenSet<string> StandardMessageFields = FrozenSet.Create(
        StringComparer.Ordinal, "quote", "text", "attachments", "linkPreview", "longText", "reactions");

    /// <summary>Kinds of a service line of the chat that tell nothing the analysis reads.</summary>
    public static readonly FrozenSet<string> ServiceUpdates = FrozenSet.Create(
        StringComparer.Ordinal,
        "simpleUpdate", "expirationTimerChange", "profileChange", "learnedProfileChange", "threadMerge", "sessionSwitchover",
        "pollTerminate");

    /// <summary>Changes of a group that change neither who is in it nor its name.</summary>
    public static readonly FrozenSet<string> OtherGroupChanges = FrozenSet.Create(
        StringComparer.Ordinal,
        "genericGroupUpdate", "groupCreationUpdate", "groupAvatarUpdate", "groupDescriptionUpdate",
        "groupMembershipAccessLevelChangeUpdate", "groupAttributesAccessLevelChangeUpdate", "groupAnnouncementOnlyChangeUpdate",
        "groupAdminStatusUpdate", "selfInvitedToGroupUpdate", "selfInvitedOtherUserToGroupUpdate", "groupUnknownInviteeUpdate",
        "groupInvitationDeclinedUpdate", "groupSelfInvitationRevokedUpdate", "groupInvitationRevokedUpdate",
        "groupJoinRequestUpdate", "groupJoinRequestCanceledUpdate", "groupSequenceOfRequestsAndCancelsUpdate",
        "groupInviteLinkResetUpdate", "groupInviteLinkEnabledUpdate", "groupInviteLinkAdminApprovalUpdate",
        "groupInviteLinkDisabledUpdate", "groupV2MigrationUpdate", "groupV2MigrationSelfInvitedUpdate",
        "groupV2MigrationInvitedMembersUpdate", "groupV2MigrationDroppedMembersUpdate", "groupExpirationTimerUpdate",
        "groupMemberLabelAccessLevelChangeUpdate", "groupTerminateChangeUpdate");
}
