using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;

public class TelegramProfileHonestyTests
{
    private static readonly DateTime SentAt = new(2025, 1, 1, 0, 0, 17, DateTimeKind.Utc);

    [Fact]
    public void TheMessagesOfALiveAccount_CarryEveryKindItsProviderLists()
    {
        // Arrange
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient());
        var telegramMessages = EveryKindOfMessage();

        // Act
        List<DtoMessage> messages = [.. telegramMessages.Select(message => message.ToDto()).OfType<DtoMessage>()];

        // Assert
        messages.Should().HaveCount(telegramMessages.Length);
        ProviderDataEvidence.ShouldMatch(provider.Profile, messages);
        ProviderDataEvidence.ShouldListTheMediaOf(provider.Profile, messages);
    }

    private static MessageBase[] EveryKindOfMessage() =>
    [
        new Message
        {
            id = 1,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            message = "see https://example.invalid",
            date = SentAt,
            edit_date = SentAt.AddHours(1),
            reply_to = new MessageReplyHeader { reply_to_msg_id = 11 },
            entities = [new MessageEntityBold { offset = 0, length = 3 }, new MessageEntityUrl { offset = 4, length = 23 }],
            grouped_id = 777,
        },
        new Message
        {
            id = 2,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            date = SentAt,
            fwd_from = new MessageFwdHeader { from_id = new PeerUser { user_id = 42 }, date = SentAt.AddDays(-7) },
            reactions = new MessageReactions
            {
                results = [new ReactionCount { reaction = new ReactionEmoji { emoticon = "👍" }, count = 1 }],
            },
        },
        new Message
        {
            id = 3,
            peer_id = new PeerChannel { channel_id = 500 },
            message = "Breaking",
            date = SentAt,
            flags = Message.Flags.post | Message.Flags.has_views,
            views = 10000,
            forwards = 25,
        },
        VideoCall(id: 4),
        new MessageService
        {
            id = 5,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            date = SentAt,
            action = new MessageActionChatAddUser { users = [7, 8] },
        },
        VoiceMessage(id: 6),
        DeclinedCall(id: 7),
        Sticker(id: 8),
        ThroughABot(id: 9),
        Poll(id: 10),
    ];

    private static MessageService VideoCall(int id) => new()
    {
        id = id,
        from_id = new PeerUser { user_id = 5 },
        peer_id = new PeerUser { user_id = 6 },
        date = SentAt,
        action = new MessageActionPhoneCall { flags = MessageActionPhoneCall.Flags.video, duration = 44 },
    };

    private static MessageService DeclinedCall(int id) => new()
    {
        id = id,
        from_id = new PeerUser { user_id = 5 },
        peer_id = new PeerUser { user_id = 6 },
        date = SentAt,
        action = new MessageActionPhoneCall { flags = MessageActionPhoneCall.Flags.has_reason, reason = new PhoneCallDiscardReasonBusy() },
    };

    private static Message Sticker(int id) => new()
    {
        id = id,
        from_id = new PeerUser { user_id = 5 },
        peer_id = new PeerChat { chat_id = 10 },
        date = SentAt,
        media = new MessageMediaDocument
        {
            document = new Document
            {
                id = 900,
                size = 2048,
                mime_type = "image/webp",
                attributes = [new DocumentAttributeSticker { alt = "🙂", stickerset = new InputStickerSetID { id = 77, access_hash = 78 } }],
            },
        },
    };

    private static Message ThroughABot(int id) => new()
    {
        id = id,
        from_id = new PeerUser { user_id = 5 },
        peer_id = new PeerChat { chat_id = 10 },
        message = "a picture from a bot",
        date = SentAt,
        via_bot_id = 4242,
    };

    private static Message Poll(int id) => new()
    {
        id = id,
        from_id = new PeerUser { user_id = 5 },
        peer_id = new PeerChat { chat_id = 10 },
        date = SentAt,
        media = new MessageMediaPoll
        {
            poll = new Poll
            {
                id = 1,
                question = new TextWithEntities { text = "Tonight?" },
                answers = [new PollAnswer { text = new TextWithEntities { text = "Yes" }, option = "1" }],
            },
            results = new PollResults { total_voters = 1, results = [new PollAnswerVoters { option = "1", voters = 1 }] },
        },
    };

    private static Message VoiceMessage(int id) => new()
    {
        id = id,
        from_id = new PeerUser { user_id = 5 },
        peer_id = new PeerChat { chat_id = 10 },
        date = SentAt,
        media = new MessageMediaDocument
        {
            document = new Document
            {
                size = 4096,
                mime_type = "audio/ogg",
                attributes = [new DocumentAttributeAudio { flags = DocumentAttributeAudio.Flags.voice, duration = 7 }],
            },
        },
    };

    [Fact]
    public void TheChatsOfALiveAccount_GiveThePeoplesContacts_AsItsProviderSays()
    {
        // Arrange
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient());
        var partner = new User { id = 6, first_name = "Pat", username = "pat_partner", phone = "380000000000" };

        // Act
        DtoDialog[] dialogs = [new() { Id = "6", Recipient = partner.ToDtoUser() }];

        // Assert
        ProviderDataEvidence.InContacts(dialogs, ownerId: "5").Should().Be(provider.Profile.Data.HasFlag(ProviderData.PeopleContacts));
    }

    [Fact]
    public void TheMemberListOfALiveAccount_HasJoinDatesInvitersAndRanks_AsItsProviderSays()
    {
        // Arrange
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient());
        var fullChat = new ChatFull
        {
            id = 9,
            participants = new ChatParticipants
            {
                chat_id = 9,
                participants =
                [
                    new ChatParticipantCreator { user_id = 1 },
                    new ChatParticipant { user_id = 3, inviter_id = 1, date = SentAt },
                ],
            },
        };

        // Act
        var participants = fullChat.ToDtoParticipants();

        // Assert
        ProviderDataEvidence.InRoster(participants).Should().Be(provider.Profile.Data.HasFlag(ProviderData.Roster));
        ProviderDataEvidence.InRosterJoins(participants).Should().Be(provider.Profile.Data.HasFlag(ProviderData.RosterJoins));
    }
}
