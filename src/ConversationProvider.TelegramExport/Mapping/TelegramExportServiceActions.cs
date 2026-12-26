using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

internal static class TelegramExportServiceActions
{
    public const string TopicCreated = "topic_created";

    private const string PhoneCall = "phone_call";
    private const string GroupCall = "group_call";
    private const string CreateGroup = "create_group";
    private const string InviteMembers = "invite_members";
    private const string RemoveMembers = "remove_members";
    private const string JoinByLink = "join_group_by_link";
    private const string JoinByRequest = "join_group_by_request";
    private const string JoinViaCommunity = "join_group_via_community";
    private const string EditTitle = "edit_group_title";

    // Seen in real exports and of no kind of their own, as in the live mapping; any other such action is reported as unknown.
    private static readonly FrozenSet<string> KnownOtherActions = new[]
    {
        "create_channel", "giveaway_launch", "conference_call", "paid_messages_price_change", "suggest_profile_photo", "poll_append_answer",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static bool IsKnownOther(string action) => KnownOtherActions.Contains(action);

    public static DtoCall ReadCall(string? action, JsonElement message) => action switch
    {
        // The export does not say whether a call had video.
        PhoneCall => new DtoCall
        {
            Type = DtoCallType.AudioCall,
            Duration = SecondsOf(message.Int64OrDigitsOf("duration_seconds") ?? 0),
            DiscardReason = message.StringOf("discard_reason") switch
            {
                "missed" => DtoCallDiscardReason.Missed,
                "busy" => DtoCallDiscardReason.Busy,
                "hangup" => DtoCallDiscardReason.Hangup,
                "disconnect" => DtoCallDiscardReason.Disconnect,
                _ => DtoCallDiscardReason.None,
            },
        },
        // A group call's start and its end are two lines: only the end carries a duration.
        GroupCall => message.Int64OrDigitsOf("duration") is { } duration
            ? new DtoCall { Type = DtoCallType.GroupCall, Duration = SecondsOf(duration) }
            : new DtoCall { Type = DtoCallType.GroupCallStart },
        _ => new DtoCall { Type = DtoCallType.None, Duration = 0 },
    };

    private static int SecondsOf(long seconds) => (int)Math.Clamp(seconds, 0, int.MaxValue);

    /// <summary>The members an action names come as display names, to be matched to ids once the whole chat is read:
    /// <paramref name="memberNames"/> is then not null, and the action's affected ids are still empty.</summary>
    public static DtoServiceAction? ReadMembership(string? action, JsonElement message, string actorId, out string?[]? memberNames)
    {
        memberNames = null;
        switch (action)
        {
            case CreateGroup or InviteMembers:
                memberNames = NamesOf(message);
                return new DtoServiceAction { Type = DtoMembershipEventType.Joined, ActorUserId = actorId };
            case JoinByLink or JoinByRequest or JoinViaCommunity:
                return new DtoServiceAction
                {
                    Type = DtoMembershipEventType.Joined,
                    AffectedUserIds = actorId.Length > 0 ? [actorId] : [],
                    ActorUserId = actorId,
                };
            case RemoveMembers:
                memberNames = NamesOf(message);
                return new DtoServiceAction { Type = DtoMembershipEventType.Left, ActorUserId = actorId };
            case EditTitle:
                return new DtoServiceAction
                {
                    Type = DtoMembershipEventType.TitleChanged,
                    NewTitle = message.StringOf("title"),
                    ActorUserId = actorId,
                };
            default:
                return null;
        }
    }

    /// <summary>What a line that is neither a member event nor a call was about, of the kinds and under the names the
    /// live mapping gives the same actions.</summary>
    /// <param name="actorUserId">Empty where the group or channel itself did it: listing its name among the people, for the
    /// event to show, would make it a member who never wrote.</param>
    /// <returns>Null for a line that says nothing of itself.</returns>
    public static DtoServiceEvent? ReadEvent(string? action, JsonElement message, string actorUserId)
    {
        (DtoServiceEventKind Kind, string? Value)? read = action switch
        {
            // A bot's own line has its words in place of an action.
            null => message.StringOf("information_text") is { } words ? (DtoServiceEventKind.CustomAction, words) : null,
            "pin_message" => (DtoServiceEventKind.Pinned, null),
            "edit_group_photo" => (DtoServiceEventKind.ChatPhotoChanged, null),
            "delete_group_photo" => (DtoServiceEventKind.ChatPhotoRemoved, null),
            "edit_chat_theme" => (DtoServiceEventKind.ThemeChanged, message.StringOf("emoticon")),
            "set_chat_wallpaper" or "set_same_chat_wallpaper" => (DtoServiceEventKind.WallpaperChanged, null),
            "set_messages_ttl" => (DtoServiceEventKind.AutoDeleteTimerChanged, NumberOf(message, "period")),
            "send_premium_gift" => (DtoServiceEventKind.Gift, "GiftPremium"),
            "gift_code_prize" => (DtoServiceEventKind.Gift, "GiftCode"),
            "send_stars_gift" => (DtoServiceEventKind.Gift, "GiftStars"),
            "send_ton_gift" => (DtoServiceEventKind.Gift, "GiftTon"),
            "send_star_gift" => (DtoServiceEventKind.Gift, "StarGift"),
            "stars_prize" => (DtoServiceEventKind.Gift, "PrizeStars"),
            "boost_apply" => (DtoServiceEventKind.Boost, NumberOf(message, "boosts")),
            "take_screenshot" => (DtoServiceEventKind.Screenshot, null),
            "joined_telegram" => (DtoServiceEventKind.ContactJoined, null),
            "clear_history" => (DtoServiceEventKind.HistoryCleared, null),
            "score_in_game" => (DtoServiceEventKind.GameScore, NumberOf(message, "score")),
            "invite_to_group_call" => (DtoServiceEventKind.GroupCallInvite, null),
            "group_call_scheduled" => (DtoServiceEventKind.GroupCallScheduled, null),
            "migrate_to_supergroup" or "migrate_from_group" => (DtoServiceEventKind.ChatUpgraded, null),
            TopicCreated => (DtoServiceEventKind.TopicCreated, message.StringOf("title")),
            "topic_edit" => (DtoServiceEventKind.TopicEdited, null),
            "send_payment" => (DtoServiceEventKind.Payment, "PaymentSent"),
            "refunded_payment" => (DtoServiceEventKind.Payment, "PaymentRefunded"),
            _ => (DtoServiceEventKind.Other, InPascalCase(action)),
        };

        return read is not (var kind, var value)
            ? null
            : new DtoServiceEvent
            {
                Kind = kind,
                ActorUserId = actorUserId.Length > 0 ? actorUserId : null,
                TargetMessageId = kind == DtoServiceEventKind.Pinned ? NumberOf(message, "message_id") : null,
                Value = value,
            };
    }

    private static string? NumberOf(JsonElement message, string name) =>
        message.Int64OrDigitsOf(name)?.ToString(CultureInfo.InvariantCulture);

    // "suggest_profile_photo" goes by the name the API gives it, "SuggestProfilePhoto".
    private static string InPascalCase(string action) =>
        string.Concat(action.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));

    private static string?[] NamesOf(JsonElement message) =>
        [.. message.ItemsOf("members").Select(member => member.ValueKind == JsonValueKind.String ? member.GetString() : null)];
}
