using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using Serilog;

using System.Collections.Concurrent;
using System.Globalization;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class MessageMappingExtensions
{
    private static readonly ConcurrentDictionary<string, byte> WarnedUnknownTypes = new(StringComparer.Ordinal);

    extension(MessageBase messageBase)
    {
        public DtoMessage? ToDto(long currentUserId = 0, PeerNameResolver? nameResolver = null)
        {
            return messageBase switch
            {
                Message msg => msg.ToDto(currentUserId, nameResolver),
                MessageService service => service.ToDto(currentUserId),
                // MessageEmpty is a non-existent / inaccessible placeholder, not a real deleted message.
                MessageEmpty => null,
                // A new schema layer can add types; a placeholder instead of a throw keeps dialog loading working.
                _ => CreateUnknownMessageDto(messageBase),
            };
        }
    }

    private static DtoMessage? CreateUnknownMessageDto(MessageBase? messageBase)
    {
        if (messageBase is null)
            return null;

        var typeName = messageBase.GetType().Name;
        if (WarnedUnknownTypes.TryAdd(typeName, 0))
            Log.Warning("Encountered unsupported Telegram message type '{TypeName}'. Mapping to placeholder.", typeName);

        return new DtoMessage
        {
            MessageId = messageBase.ID.ToString(CultureInfo.InvariantCulture),
            FromId = string.Empty,
            Date = messageBase.Date,
            Media = new DtoMedia(),
            Call = new DtoCall(),
        };
    }

    private static DtoCall MapCallAction(MessageAction action)
    {
        return action switch
        {
            MessageActionPhoneCall phoneCall => new DtoCall
            {
                Type = phoneCall.flags.HasFlag(MessageActionPhoneCall.Flags.video) ? DtoCallType.VideoCall : DtoCallType.AudioCall,
                Duration = phoneCall.duration,
                DiscardReason = MapDiscardReason(phoneCall.reason),
            },
            // A group call's start and its end are two messages: only the end carries a duration.
            MessageActionGroupCall groupCall => groupCall.flags.HasFlag(MessageActionGroupCall.Flags.has_duration)
                ? new DtoCall { Type = DtoCallType.GroupCall, Duration = groupCall.duration }
                : new DtoCall { Type = DtoCallType.GroupCallStart },
            _ => new DtoCall { Type = DtoCallType.None, Duration = 0 },
        };
    }

    private static DtoCallDiscardReason MapDiscardReason(PhoneCallDiscardReason reason)
    {
        return reason switch
        {
            PhoneCallDiscardReasonMissed => DtoCallDiscardReason.Missed,
            PhoneCallDiscardReasonBusy => DtoCallDiscardReason.Busy,
            PhoneCallDiscardReasonHangup => DtoCallDiscardReason.Hangup,
            PhoneCallDiscardReasonDisconnect => DtoCallDiscardReason.Disconnect,
            _ => DtoCallDiscardReason.None,
        };
    }

    extension(Message model)
    {
        public DtoMessage ToDto(long currentUserId = 0, PeerNameResolver? nameResolver = null)
        {
            var fromId = ResolveFromId(
                model.from_id, model.peer_id, model.flags.HasFlag(Message.Flags.out_), model.flags.HasFlag(Message.Flags.post), currentUserId);
            var reactions = MapReactions(model.reactions);

            // has_views gates both views and forwards; unset on ordinary dialog messages, so those keep null counters.
            var hasViewCounters = model.flags.HasFlag(Message.Flags.has_views);
            // Only with the comments flag do replies.replies / channel_id describe a post's comment section.
            var commentSection = model.replies is { } replies && replies.flags.HasFlag(MessageReplies.Flags.comments)
                ? replies
                : null;

            return new DtoMessage
            {
                MessageId = model.id.ToString(CultureInfo.InvariantCulture),
                FromId = fromId,
                ForwardInfo = MapForwardInfo(model.fwd_from, nameResolver),
                Date = model.Date,
                Text = model.message,
                Media = model.media?.ToDto() ?? new DtoMedia(),
                Call = new DtoCall(),
                ReplyToMessageId = RepliedMessageId(model.ReplyTo as MessageReplyHeader, model.peer_id),
                // Telegram bumps edit_date for reactions and pinning too; edit_hide flags those.
                EditDate = model.edit_date != default && !model.flags.HasFlag(Message.Flags.edit_hide) ? model.edit_date : null,
                Reactions = reactions,
                ReactorsFetched = InlineReactorsComplete(reactions),
                Entities = MapEntities(model.entities),
                ViaBotId = model.via_bot_id != 0 ? model.via_bot_id.ToString(CultureInfo.InvariantCulture) : string.Empty,
                ViaBotName = model.via_bot_id != 0 ? nameResolver?.ResolveBot(model.via_bot_id) : null,
                GroupedId = model.grouped_id != 0 ? model.grouped_id.ToString(CultureInfo.InvariantCulture) : string.Empty,
                IsPinned = model.flags.HasFlag(Message.Flags.pinned),
                Views = hasViewCounters ? model.views : null,
                ForwardsCount = hasViewCounters ? model.forwards : null,
                CommentsCount = commentSection?.replies,
                PostAuthor = model.post_author ?? string.Empty,
                IsPost = model.flags.HasFlag(Message.Flags.post),
            };
        }
    }

    // The message answered may be of another chat, whose ids would name an unrelated message here, or of none at all:
    // a quote from a chat the account does not see comes without an id.
    private static string? RepliedMessageId(MessageReplyHeader? reply, Peer? chat)
    {
        if (reply is null or { reply_to_msg_id: 0 })
            return null;

        // In a supergroup with topics a message that answers none names the line that opened its topic.
        if (reply.flags.HasFlag(MessageReplyHeader.Flags.forum_topic) && !reply.flags.HasFlag(MessageReplyHeader.Flags.has_reply_to_top_id))
            return null;

        var isOfThisChat = reply.reply_to_peer_id is not { } peer || (peer.GetType() == chat?.GetType() && peer.ID == chat.ID);
        return isOfThisChat ? reply.reply_to_msg_id.ToString(CultureInfo.InvariantCulture) : null;
    }

    // Private chats omit from_id; the outgoing flag tells whether the current user is the sender, else the peer is. So does
    // a supergroup of an admin who writes as the group itself: there the group is the author, as a channel is not of a post.
    private static string ResolveFromId(Peer? fromId, Peer? peerId, bool isOutgoing, bool isPost, long currentUserId)
    {
        if (fromId is not null)
            return fromId.ID.ToString(CultureInfo.InvariantCulture);

        if (peerId is PeerChannel supergroup && !isPost)
            return supergroup.channel_id.ToString(CultureInfo.InvariantCulture);

        if (peerId is not PeerUser peerUser)
            return string.Empty;

        if (!isOutgoing)
            return peerUser.user_id.ToString(CultureInfo.InvariantCulture);

        return currentUserId > 0 ? currentUserId.ToString(CultureInfo.InvariantCulture) : string.Empty;
    }

    private static DtoForwardInfo? MapForwardInfo(MessageFwdHeader? header, PeerNameResolver? nameResolver)
    {
        if (header is null)
            return null;

        // from_name is set when the original author hid their account.
        var sourceName = !string.IsNullOrEmpty(header.from_name)
            ? header.from_name
            : header.from_id is not null ? (nameResolver ?? PeerNameResolver.Empty).Resolve(header.from_id) : string.Empty;

        return new DtoForwardInfo
        {
            SourceUserId = header.from_id is PeerUser sourceUser ? sourceUser.user_id.ToString(CultureInfo.InvariantCulture) : string.Empty,
            SourceName = sourceName,
            OriginalDate = header.date,
        };
    }

    private static List<DtoTextEntity> MapEntities(MessageEntity[] entities)
    {
        if (entities is not { Length: > 0 })
            return [];

        return entities.Select(entity => new DtoTextEntity
        {
            Type = entity switch
            {
                MessageEntityMentionName => DtoTextEntityType.MentionName,
                MessageEntityMention => DtoTextEntityType.Mention,
                MessageEntityTextUrl => DtoTextEntityType.TextUrl,
                MessageEntityUrl => DtoTextEntityType.Url,
                MessageEntityHashtag => DtoTextEntityType.Hashtag,
                MessageEntityBotCommand => DtoTextEntityType.BotCommand,
                MessageEntityCode => DtoTextEntityType.Code,
                MessageEntityPre => DtoTextEntityType.Pre,
                MessageEntitySpoiler => DtoTextEntityType.Spoiler,
                MessageEntityCustomEmoji => DtoTextEntityType.CustomEmoji,
                MessageEntityBold => DtoTextEntityType.Bold,
                MessageEntityItalic => DtoTextEntityType.Italic,
                MessageEntityUnderline => DtoTextEntityType.Underline,
                MessageEntityStrike => DtoTextEntityType.Strikethrough,
                MessageEntityBlockquote => DtoTextEntityType.Blockquote,
                _ => DtoTextEntityType.Other,
            },
            Offset = entity.offset,
            Length = entity.length,
            Url = (entity as MessageEntityTextUrl)?.url ?? string.Empty,
            UserId = entity is MessageEntityMentionName mentionName
                ? mentionName.user_id.ToString(CultureInfo.InvariantCulture)
                : string.Empty,
        }).ToList();
    }

    private static List<DtoReaction> MapReactions(MessageReactions reactions)
    {
        if ((reactions?.results) is null)
            return [];

        var mapped = reactions.results.Select(r => new DtoReaction
        {
            Emoji = GetReactionEmoji(r.reaction),
            Count = r.count,
            IsCustomEmoji = r.reaction is ReactionCustomEmoji,
        }).ToList();

        // recent_reactions carries the last few reactors inline, so most messages need no follow-up call.
        ReactorAttribution.Assign(mapped, ReactionListMapping.MapReactors(reactions.recent_reactions));

        return mapped;
    }

    // recent_reactions is capped and skips anonymous/channel reactors: complete only when the ids add up to Σ Count.
    private static bool InlineReactorsComplete(List<DtoReaction> reactions) =>
        reactions.Count > 0 && reactions.Sum(r => r.ReactorUserIds?.Count ?? 0) == reactions.Sum(r => r.Count);

    internal static string GetReactionEmoji(Reaction reaction)
    {
        return reaction switch
        {
            ReactionEmoji emoji => emoji.emoticon,
            ReactionCustomEmoji custom => custom.document_id.ToString(CultureInfo.InvariantCulture),
            ReactionPaid => DtoReaction.PaidStarEmoji,
            _ => DtoReaction.UnknownEmoji
        };
    }

    extension(MessageService model)
    {
        public DtoMessage ToDto(long currentUserId = 0)
        {
            var fromId = ResolveFromId(
                model.from_id, model.peer_id, model.flags.HasFlag(MessageService.Flags.out_), model.flags.HasFlag(MessageService.Flags.post), currentUserId);
            // A supergroup does its own upgrade, and whatever an admin hidden behind it does: no person to name.
            var actorId = (model.from_id ?? model.peer_id) is PeerUser ? fromId : string.Empty;
            var serviceAction = MapMembershipAction(model.action, actorId);
            var call = MapCallAction(model.action);

            return new DtoMessage
            {
                MessageId = model.id.ToString(CultureInfo.InvariantCulture),
                // Only a call stays attributed, so the Calls statistics keep counting it. Any other service line is no
                // one's message: a member event or a rename carries its actor on the action, and the rest (a pin, a new
                // chat photo, a theme, a timer…) is kept only as a row of the history.
                FromId = call.Type == DtoCallType.None ? string.Empty : fromId,
                Date = model.Date,
                Media = new DtoMedia(),
                Call = call,
                ServiceAction = serviceAction,
                ServiceEvent = serviceAction is null && call.Type == DtoCallType.None ? MapServiceEvent(model, actorId) : null,
            };
        }
    }

    private static DtoServiceEvent? MapServiceEvent(MessageService model, string actorId)
    {
        if (model.action is null)
            return null;

        (DtoServiceEventKind Kind, string? Value) mapped = model.action switch
        {
            MessageActionPinMessage => (DtoServiceEventKind.Pinned, null),
            MessageActionChatEditPhoto => (DtoServiceEventKind.ChatPhotoChanged, null),
            MessageActionChatDeletePhoto => (DtoServiceEventKind.ChatPhotoRemoved, null),
            MessageActionSetChatTheme theme => (DtoServiceEventKind.ThemeChanged, (theme.theme as ChatTheme)?.emoticon),
            MessageActionSetChatWallPaper => (DtoServiceEventKind.WallpaperChanged, null),
            MessageActionSetMessagesTTL timer => (DtoServiceEventKind.AutoDeleteTimerChanged, timer.period.ToString(CultureInfo.InvariantCulture)),
            MessageActionGiftPremium or MessageActionGiftCode or MessageActionGiftStars or MessageActionStarGift
                or MessageActionStarGiftUnique or MessageActionGiftTon or MessageActionPrizeStars
                => (DtoServiceEventKind.Gift, ActionName(model.action)),
            MessageActionBoostApply boost => (DtoServiceEventKind.Boost, boost.boosts.ToString(CultureInfo.InvariantCulture)),
            MessageActionScreenshotTaken => (DtoServiceEventKind.Screenshot, null),
            MessageActionContactSignUp => (DtoServiceEventKind.ContactJoined, null),
            MessageActionHistoryClear => (DtoServiceEventKind.HistoryCleared, null),
            MessageActionGameScore score => (DtoServiceEventKind.GameScore, score.score.ToString(CultureInfo.InvariantCulture)),
            MessageActionInviteToGroupCall => (DtoServiceEventKind.GroupCallInvite, null),
            MessageActionGroupCallScheduled => (DtoServiceEventKind.GroupCallScheduled, null),
            MessageActionChatMigrateTo or MessageActionChannelMigrateFrom => (DtoServiceEventKind.ChatUpgraded, null),
            MessageActionTopicCreate topic => (DtoServiceEventKind.TopicCreated, topic.title),
            MessageActionTopicEdit => (DtoServiceEventKind.TopicEdited, null),
            MessageActionCustomAction custom => (DtoServiceEventKind.CustomAction, custom.message),
            MessageActionPaymentSent or MessageActionPaymentSentMe or MessageActionPaymentRefunded
                => (DtoServiceEventKind.Payment, ActionName(model.action)),
            _ => (DtoServiceEventKind.Other, ActionName(model.action)),
        };

        return new DtoServiceEvent
        {
            Kind = mapped.Kind,
            ActorUserId = string.IsNullOrEmpty(actorId) ? null : actorId,
            TargetMessageId = mapped.Kind == DtoServiceEventKind.Pinned && model.reply_to is MessageReplyHeader header
                ? header.reply_to_msg_id.ToString(CultureInfo.InvariantCulture)
                : null,
            Value = mapped.Value,
        };
    }

    // The type name without its common prefix: "StarGift", "WebViewDataSent".
    private static string ActionName(MessageAction action)
    {
        const string prefix = nameof(MessageAction);
        var name = action.GetType().Name;
        return name.StartsWith(prefix, StringComparison.Ordinal) ? name[prefix.Length..] : name;
    }

    private static DtoServiceAction? MapMembershipAction(MessageAction action, string actorId)
    {
        return action switch
        {
            MessageActionChatAddUser add => Joined(ToIdList(add.users), actorId),
            MessageActionChatCreate create => Joined(ToIdList(create.users), actorId),
            // A self-join: the joining user is the message's from_id.
            MessageActionChatJoinedByLink or MessageActionChatJoinedByRequest or MessageActionChatJoinedViaCommunity
                => Joined(SingleId(actorId), actorId),
            // user_id is the affected member, from_id the actor (equal for a self-leave).
            MessageActionChatDeleteUser delete => new DtoServiceAction
            {
                Type = DtoMembershipEventType.Left,
                AffectedUserIds = SingleId(delete.user_id.ToString(CultureInfo.InvariantCulture)),
                ActorUserId = actorId,
            },
            MessageActionChatEditTitle edit => new DtoServiceAction
            {
                Type = DtoMembershipEventType.TitleChanged,
                NewTitle = edit.title,
                ActorUserId = actorId,
            },
            _ => null,
        };
    }

    private static DtoServiceAction Joined(List<string> affectedUserIds, string actorId) => new()
    {
        Type = DtoMembershipEventType.Joined,
        AffectedUserIds = affectedUserIds,
        ActorUserId = actorId,
    };

    private static List<string> ToIdList(long[] ids) =>
        ids is null ? [] : ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList();

    private static List<string> SingleId(string id) =>
        string.IsNullOrEmpty(id) ? [] : [id];
}
