using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Models;

using Serilog;

using System.Globalization;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class ChatChannelMappingExtensions
{
    extension(Chat model)
    {
        public DtoChat ToDtoChat()
        {
            return new DtoChat
            {
                Id = model.id.ToString(CultureInfo.InvariantCulture),
                Title = model.title ?? string.Empty,
                MembersCount = model.participants_count,
                Photo = model.photo.ToChatPhotoDto(),
            };
        }
    }

    extension(Channel model)
    {
        /// <summary>What Telegram calls a monoforum is flagged as a supergroup too, but holds people's messages to a
        /// channel.</summary>
        public bool IsPeopleSupergroup => model.flags.HasFlag(Channel.Flags.megagroup) && !model.flags2.HasFlag(Channel.Flags2.monoforum);

        /// <summary><see cref="Channel.MainUsername"/> already folds the legacy and collectible usernames.</summary>
        public DtoChannel ToDtoChannel()
        {
            return new DtoChannel
            {
                Id = model.id.ToString(CultureInfo.InvariantCulture),
                AccessHash = model.access_hash.ToString(CultureInfo.InvariantCulture),
                Title = model.title ?? string.Empty,
                Username = model.MainUsername ?? string.Empty,
                SubscribersCount = model.participants_count,
                Photo = model.photo.ToChatPhotoDto(),
            };
        }

        /// <summary>A supergroup, which Telegram keeps as a channel.</summary>
        public DtoChat ToDtoChat()
        {
            return new DtoChat
            {
                Id = model.id.ToString(CultureInfo.InvariantCulture),
                AccessHash = model.access_hash.ToString(CultureInfo.InvariantCulture),
                Title = model.title ?? string.Empty,
                MembersCount = model.participants_count,
                Photo = model.photo.ToChatPhotoDto(),
            };
        }

        /// <summary>The group or channel in whose name a message of a supergroup is written.</summary>
        public DtoUser ToAuthor() => new()
        {
            Id = model.id.ToString(CultureInfo.InvariantCulture),
            FirstName = model.title ?? string.Empty,
            UserName = string.Empty,
        };
    }

    extension(Channels_ChannelParticipants model)
    {
        public IReadOnlyList<DtoChatParticipant> ToDtoParticipants() =>
            [.. (model.participants ?? [])
                .Where(participant => participant?.IsInGroup == true)
                .Select(participant => participant.ToDtoParticipant())];
    }

    extension(ChannelParticipantBase model)
    {
        /// <summary>Telegram tells a member who may not write, say, as a banned one that has not left.</summary>
        public bool IsInGroup => model switch
        {
            ChannelParticipantLeft => false,
            ChannelParticipantBanned restricted =>
                !restricted.flags.HasFlag(ChannelParticipantBanned.Flags.left)
                && !restricted.banned_rights.flags.HasFlag(ChatBannedRights.Flags.view_messages),
            _ => true,
        };

        // Of a supergroup Telegram tells the inviters of the account and the admins alone; a list of those would read as
        // everyone who was invited, so none is taken.
        public DtoChatParticipant ToDtoParticipant()
        {
            DateTime joined = model switch
            {
                ChannelParticipant member => member.date,
                ChannelParticipantSelf self => self.date,
                ChannelParticipantAdmin admin => admin.date,
                ChannelParticipantBanned restricted => restricted.date,
                _ => default,
            };

            return new DtoChatParticipant
            {
                UserId = model.UserId.ToString(CultureInfo.InvariantCulture),
                JoinedDate = joined != default ? joined : null,
                Rank = model switch
                {
                    ChannelParticipantCreator => DtoChatParticipantRank.Creator,
                    ChannelParticipantAdmin => DtoChatParticipantRank.Admin,
                    _ => DtoChatParticipantRank.Member,
                },
            };
        }
    }

    extension(ChatFullBase model)
    {
        public IReadOnlyList<DtoChatParticipant> ToDtoParticipants()
        {
            if (model is not ChatFull chatFull)
                return [];

            switch (chatFull.participants)
            {
                case ChatParticipants list:
                    return (list.participants ?? [])
                        .Where(participant => participant is not null)
                        .Select(participant => participant.ToDtoParticipant())
                        .ToList();

                case ChatParticipantsForbidden:
                    Log.Debug("Chat {ChatId} refused its participant list; roster metadata unavailable.", chatFull.id);
                    return [];

                default:
                    return [];
            }
        }
    }

    extension(ChatParticipantBase model)
    {
        public DtoChatParticipant ToDtoParticipant()
        {
            // ChatParticipantAdmin derives from ChatParticipant; the creator has no inviter or join date.
            var joined = model as ChatParticipant;

            return new DtoChatParticipant
            {
                UserId = model.UserId.ToString(CultureInfo.InvariantCulture),
                InviterUserId = joined?.inviter_id > 0 ? joined.inviter_id.ToString(CultureInfo.InvariantCulture) : null,
                JoinedDate = joined?.date is { } date && date != default ? date : null,
                Rank = model switch
                {
                    ChatParticipantCreator => DtoChatParticipantRank.Creator,
                    ChatParticipantAdmin => DtoChatParticipantRank.Admin,
                    _ => DtoChatParticipantRank.Member,
                },
            };
        }
    }

    extension(ChatPhoto? photo)
    {
        public DtoPhoto? ToChatPhotoDto()
        {
            // An empty chat photo comes through as null.
            return photo is null ? null : new DtoPhoto { PhotoLocation = new WTelegramChatPhotoLocation(photo) };
        }
    }

    extension(DtoInputPeer? model)
    {
        public InputPeer? ToInputPeer()
        {
            if (model is null)
                return null;

            if (!long.TryParse(model.Id, CultureInfo.InvariantCulture, out var id))
                throw new ArgumentException("Invalid id", nameof(model));

            var accessHash = long.TryParse(model.AccessHash, CultureInfo.InvariantCulture, out var parsedAccessHash) ? parsedAccessHash : 0;

            return model.PeerType switch
            {
                DtoInputPeerType.User => new InputPeerUser(id, accessHash),
                DtoInputPeerType.Chat => new InputPeerChat(id),
                DtoInputPeerType.Channel or DtoInputPeerType.Supergroup => new InputPeerChannel(id, ParseChannelAccessHash(model.AccessHash)),
                _ => throw new NotSupportedException($"Peer type {model.PeerType} is not supported")
            };
        }
    }

    // Unlike a user peer, where a zero hash still resolves for contacts, a channel peer without one is a mapping bug.
    private static long ParseChannelAccessHash(string? accessHash) =>
        long.TryParse(accessHash, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new ArgumentException("Channel peer requires an access hash", nameof(accessHash));

    extension(Messages_Dialogs dialogs)
    {
        public DtoUserConversations ToDto()
        {
            var topMessages = IndexTopMessages(dialogs.messages);
            var dtoDialogs = new List<DtoDialog>();
            var dtoChats = new List<DtoChat>();
            var dtoChannels = new List<DtoChannel>();

            foreach (var dialog in dialogs.dialogs.OfType<Dialog>())
            {
                var topMessage = topMessages.GetValueOrDefault(PeerKey(dialog.Peer));
                switch (dialog.Peer)
                {
                    case PeerUser peerUser when TryMapDialog(dialogs.users, peerUser, topMessage) is { } dtoDialog:
                        dtoDialogs.Add(dtoDialog);
                        break;
                    case PeerChat peerChat when TryMapBasicChat(dialogs.chats, peerChat, topMessage) is { } dtoChat:
                        dtoChats.Add(dtoChat);
                        break;
                    case PeerChannel peerChannel when TryMapSupergroup(dialogs.chats, peerChannel, topMessage) is { } supergroup:
                        dtoChats.Add(supergroup);
                        break;
                    case PeerChannel peerChannel when TryMapBroadcastChannel(dialogs.chats, peerChannel, topMessage) is { } dtoChannel:
                        dtoChannels.Add(dtoChannel);
                        break;
                }
            }

            return new DtoUserConversations
            {
                Chats = JoinUpgraded(dtoChats, dialogs.chats),
                // Stable: people keep the server's order ahead of bots.
                Dialogs = dtoDialogs.OrderBy(d => d.Recipient is { IsBot: true }).ToArray(),
                Channels = dtoChannels,
            };
        }
    }

    // Telegram goes on listing the chat a group left behind when it became a supergroup. The supergroup's history takes that
    // chat in, so where both are listed the old one goes.
    private static List<DtoChat> JoinUpgraded(List<DtoChat> listed, Dictionary<long, ChatBase> chats)
    {
        var formerIds = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var chat in chats.Values.OfType<Chat>())
        {
            if (chat.migrated_to is { ChannelId: var supergroupId })
                formerIds[supergroupId.ToString(CultureInfo.InvariantCulture)] = chat.id.ToString(CultureInfo.InvariantCulture);
        }

        var takenIn = new HashSet<string>(StringComparer.Ordinal);
        foreach (var supergroup in listed.Where(group => group.AccessHash is not null))
        {
            if (formerIds.TryGetValue(supergroup.Id, out var formerId))
            {
                supergroup.FormerId = formerId;
                takenIn.Add(formerId);
            }
        }

        return [.. listed.Where(group => group.AccessHash is not null || !takenIn.Contains(group.Id))];
    }

    // Users, chats and channels number their ids independently, so a top message is matched by peer kind as well.
    private static (Type PeerType, long PeerId) PeerKey(Peer peer) => (peer.GetType(), peer.ID);

    private static Dictionary<(Type PeerType, long PeerId), TopMessage> IndexTopMessages(MessageBase[] messages)
    {
        var topMessages = new Dictionary<(Type PeerType, long PeerId), TopMessage>();
        foreach (var message in messages)
        {
            if (message?.Peer is { } peer)
                topMessages[PeerKey(peer)] = new TopMessage(
                    message.ID.ToString(CultureInfo.InvariantCulture),
                    message.Date != default ? message.Date : null);
        }

        return topMessages;
    }

    private static DtoDialog? TryMapDialog(Dictionary<long, User> users, PeerUser peer, TopMessage? topMessage)
    {
        if (!users.TryGetValue(peer.user_id, out var user) || user.ToDtoUser() is not { } dtoUser)
            return null;

        return new DtoDialog
        {
            Id = new DialogId { Id = dtoUser.Id },
            Recipient = dtoUser,
            LastMessageId = topMessage?.Id,
            LastMessageDate = topMessage?.Date,
        };
    }

    private static DtoChat? TryMapBasicChat(Dictionary<long, ChatBase> chats, PeerChat peer, TopMessage? topMessage)
    {
        if (!chats.TryGetValue(peer.chat_id, out var chatBase) || chatBase is not Chat chat)
            return null;

        var dtoChat = chat.ToDtoChat();
        dtoChat.LastMessageDate = topMessage?.Date;
        return dtoChat;
    }

    /// <summary>A supergroup of a size the app analyzes; one of an unknown size, which Telegram refused to tell, is left
    /// out.</summary>
    private static DtoChat? TryMapSupergroup(Dictionary<long, ChatBase> chats, PeerChannel peer, TopMessage? topMessage)
    {
        if (!chats.TryGetValue(peer.channel_id, out var chatBase)
            || chatBase is not Channel { IsPeopleSupergroup: true, participants_count: > 0 and <= ProviderLimits.MaxGroupMembers } supergroup)
            return null;

        var dtoChat = supergroup.ToDtoChat();
        dtoChat.LastMessageDate = topMessage?.Date;
        return dtoChat;
    }

    private static DtoChannel? TryMapBroadcastChannel(
        Dictionary<long, ChatBase> chats, PeerChannel peer, TopMessage? topMessage)
    {
        if (!chats.TryGetValue(peer.channel_id, out var channelBase))
            return null;

        switch (channelBase)
        {
            case Channel channel
                when channel.flags.HasFlag(Channel.Flags.broadcast) && !channel.flags.HasFlag(Channel.Flags.megagroup):
                var dtoChannel = channel.ToDtoChannel();
                dtoChannel.LastMessageId = topMessage?.Id;
                dtoChannel.LastMessageDate = topMessage?.Date;
                return dtoChannel;
            case ChannelForbidden forbidden:
                Log.Debug("Channel {ChannelId} is forbidden; skipping (no history access).", forbidden.id);
                return null;
            default:
                return null;
        }
    }

    private sealed record TopMessage(string Id, DateTime? Date);
}
