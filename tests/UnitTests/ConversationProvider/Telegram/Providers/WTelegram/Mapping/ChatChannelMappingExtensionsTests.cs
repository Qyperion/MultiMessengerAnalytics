using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class ChatChannelMappingExtensionsTests
{
    [Fact]
    public void ToInputPeer_DtoInputPeerUser_ReturnsInputPeerUser()
    {
        // Arrange
        var dto = new DtoInputPeer { Id = "123", AccessHash = "456", PeerType = DtoInputPeerType.User };

        // Act
        var inputPeer = dto.ToInputPeer();

        // Assert
        var userPeer = inputPeer.Should().BeOfType<InputPeerUser>().Which;
        userPeer.ID.Should().Be(123);
        userPeer.access_hash.Should().Be(456);
    }

    [Fact]
    public void ToInputPeer_DtoInputPeerChat_ReturnsInputPeerChat()
    {
        // Arrange
        var dto = new DtoInputPeer { Id = "123", PeerType = DtoInputPeerType.Chat };

        // Act
        var inputPeer = dto.ToInputPeer();

        // Assert
        inputPeer.Should().BeOfType<InputPeerChat>();
        inputPeer.ID.Should().Be(123);
    }

    [Fact]
    public void ToInputPeer_DtoInputPeerWithInvalidId_ThrowsArgumentException()
    {
        // Arrange
        var dto = new DtoInputPeer { Id = "not-a-number", PeerType = DtoInputPeerType.User };

        // Act
        var act = () => dto.ToInputPeer();

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithParameterName("model");
    }

    [Fact]
    public void ToInputPeer_DtoInputPeerWithInvalidAccessHash_DefaultsAccessHashToZero()
    {
        // Arrange
        var dto = new DtoInputPeer { Id = "123", AccessHash = "not-a-number", PeerType = DtoInputPeerType.User };

        // Act
        var inputPeer = dto.ToInputPeer();

        // Assert
        var userPeer = inputPeer.Should().BeOfType<InputPeerUser>().Which;
        userPeer.ID.Should().Be(123);
        userPeer.access_hash.Should().Be(0);
    }

    [Fact]
    public void ToInputPeer_DtoInputPeerWithUnsupportedPeerType_ThrowsNotSupportedException()
    {
        // Arrange
        var dto = new DtoInputPeer { Id = "123", PeerType = (DtoInputPeerType)999 };

        // Act
        var act = () => dto.ToInputPeer();

        // Assert
        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void ToInputPeer_DtoInputPeerChannel_ReturnsInputPeerChannel()
    {
        // Arrange
        var dto = new DtoInputPeer { Id = "123", AccessHash = "456", PeerType = DtoInputPeerType.Channel };

        // Act
        var inputPeer = dto.ToInputPeer();

        // Assert
        var channelPeer = inputPeer.Should().BeOfType<InputPeerChannel>().Which;
        channelPeer.channel_id.Should().Be(123);
        channelPeer.access_hash.Should().Be(456);
    }

    [Fact]
    public void ToInputPeer_DtoInputPeerChannel_ReadsInvariantAccessHashUnderCustomCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "~";
        using var scope = CultureScope.Use(culture);
        var dto = new DtoInputPeer { Id = "123", AccessHash = "-456", PeerType = DtoInputPeerType.Channel };

        var peer = dto.ToInputPeer().Should().BeOfType<InputPeerChannel>().Which;

        peer.access_hash.Should().Be(-456);
    }

    [Fact]
    public void ToInputPeer_DtoInputPeerChannelWithoutAccessHash_ThrowsArgumentException()
    {
        // Arrange — a channel peer is unusable without an access hash, so this is a mapping bug, not a degradable state.
        var dto = new DtoInputPeer { Id = "123", PeerType = DtoInputPeerType.Channel };

        // Act
        var act = () => dto.ToInputPeer();

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ToDto_MessagesDialogs_OrdersUsersBeforeBotsIgnoresMissingUsersAndMapsChats()
    {
        // Arrange
        var dialogs = new Messages_Dialogs
        {
            dialogs =
            [
                new Dialog { peer = new PeerUser { user_id = 2 } },
                new Dialog { peer = new PeerUser { user_id = 99 } },
                new Dialog { peer = new PeerUser { user_id = 1 } },
                new Dialog { peer = new PeerChat { chat_id = 10 } },
            ],
            messages =
            [
                new Message { id = 1001, peer_id = new PeerUser { user_id = 1 } },
                new Message { id = 1002, peer_id = new PeerUser { user_id = 2 } },
                new Message { id = 1003, peer_id = new PeerChat { chat_id = 10 } },
            ],
            users = new Dictionary<long, User>
            {
                [1] = new() { id = 1, first_name = "Human" },
                [2] = new() { id = 2, first_name = "Bot", flags = User.Flags.bot },
            },
            chats = new Dictionary<long, ChatBase>
            {
                [10] = new Chat { id = 10, title = "Group", participants_count = 3 },
            },
        };

        // Act
        var dto = dialogs.ToDto();

        // Assert
        dto.Dialogs.Should().HaveCount(2);
        dto.Dialogs.Select(dialog => dialog.Recipient!.Id.ToString()).Should().Equal("1", "2");
        dto.Dialogs.Select(dialog => dialog.LastMessageId).Should().Equal("1001", "1002");
        dto.Chats.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Id = "10",
            Title = "Group",
            MembersCount = 3,
        });
    }

    [Fact]
    public void ToDtoChat_Chat_MapsFieldsAndPhoto()
    {
        // Arrange
        var chat = new Chat
        {
            id = 42,
            title = "Group",
            participants_count = 7,
            photo = new ChatPhoto(),
        };

        // Act
        var dto = chat.ToDtoChat();

        // Assert
        dto.Id.Should().Be("42");
        dto.Title.Should().Be("Group");
        dto.MembersCount.Should().Be(7);
        dto.Photo.Should().NotBeNull();
    }

    [Fact]
    public void ToDtoChannel_BroadcastChannel_MapsAccessHashAndSubscribers()
    {
        // Arrange
        var channel = new Channel
        {
            id = 500,
            access_hash = 999,
            title = "News",
            username = "newschan",
            participants_count = 1234,
            flags = Channel.Flags.broadcast | Channel.Flags.has_username | Channel.Flags.has_access_hash,
            photo = new ChatPhoto(),
        };

        // Act
        var dto = channel.ToDtoChannel();

        // Assert
        dto.Id.Should().Be("500");
        dto.AccessHash.Should().Be("999");
        dto.Title.Should().Be("News");
        dto.Username.Should().Be("newschan");
        dto.SubscribersCount.Should().Be(1234);
        dto.Photo.Should().NotBeNull();
    }

    [Fact]
    public void ToDto_MessagesDialogs_KeepsBroadcastChannelAndDropsLargeSupergroup()
    {
        // Arrange — one broadcast channel and one supergroup of a size out of scope arrive in the same dialog list.
        var dialogs = new Messages_Dialogs
        {
            dialogs =
            [
                new Dialog { peer = new PeerChannel { channel_id = 500 } },
                new Dialog { peer = new PeerChannel { channel_id = 600 } },
            ],
            messages =
            [
                new Message { id = 5001, peer_id = new PeerChannel { channel_id = 500 } },
            ],
            users = [],
            chats = new Dictionary<long, ChatBase>
            {
                [500] = new Channel { id = 500, access_hash = 11, title = "Broadcast", participants_count = 10, flags = Channel.Flags.broadcast },
                [600] = new Channel { id = 600, access_hash = 22, title = "Crowd", participants_count = ProviderLimits.MaxGroupMembers + 1, flags = Channel.Flags.megagroup | Channel.Flags.has_participants_count },
            },
        };

        // Act
        var dto = dialogs.ToDto();

        // Assert
        dto.Chats.Should().BeEmpty();
        dto.Channels.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Id = "500",
            AccessHash = "11",
            Title = "Broadcast",
            SubscribersCount = 10,
        });
        dto.Channels.Single().LastMessageId.Should().Be("5001");
    }

    [Fact]
    public void ToDto_MessagesDialogs_SupergroupOfUpToTheLimit_IsAGroupWithAnAccessHash_ButAMonoforumOrOneOfUnknownSizeIsNone()
    {
        // Arrange
        const Channel.Flags supergroup = Channel.Flags.megagroup | Channel.Flags.has_participants_count;
        var newest = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);
        var dialogs = new Messages_Dialogs
        {
            dialogs =
            [
                new Dialog { peer = new PeerChannel { channel_id = 600 } },
                new Dialog { peer = new PeerChannel { channel_id = 601 } },
                new Dialog { peer = new PeerChannel { channel_id = 602 } },
            ],
            messages = [new Message { id = 77, date = newest, peer_id = new PeerChannel { channel_id = 600 } }],
            users = [],
            chats = new Dictionary<long, ChatBase>
            {
                [600] = new Channel { id = 600, access_hash = 22, title = "Hikers", participants_count = ProviderLimits.MaxGroupMembers, flags = supergroup },
                [601] = new Channel { id = 601, access_hash = 23, title = "To the editors", participants_count = 2, flags = supergroup, flags2 = Channel.Flags2.monoforum },
                [602] = new Channel { id = 602, access_hash = 24, title = "Closed to us", flags = Channel.Flags.megagroup },
            },
        };

        // Act
        var dto = dialogs.ToDto();

        // Assert
        dto.Channels.Should().BeEmpty();
        var group = dto.Chats.Should().ContainSingle().Which;
        group.Should().BeEquivalentTo(new
        {
            Id = "600",
            AccessHash = "22",
            Title = "Hikers",
            MembersCount = ProviderLimits.MaxGroupMembers,
            LastMessageDate = newest,
            LastMessageId = (string?)null,
        });
        var peer = group.InputPeer.ToInputPeer().Should().BeOfType<InputPeerChannel>().Which;
        (peer.channel_id, peer.access_hash).Should().Be((600, 22));
    }

    [Theory]
    [InlineData(5, "601", "42")]
    [InlineData(ProviderLimits.MaxGroupMembers + 1, "41,42", null)]
    public void ToDto_MessagesDialogs_ChatAGroupLeftWhenUpgraded_GoesOnlyWhenItsSupergroupIsListed(
        int supergroupMembers, string expectedIds, string? expectedFormerId)
    {
        // Arrange — Telegram lists both halves of the group.
        var dialogs = new Messages_Dialogs
        {
            dialogs =
            [
                new Dialog { peer = new PeerChat { chat_id = 41 } },
                new Dialog { peer = new PeerChat { chat_id = 42 } },
                new Dialog { peer = new PeerChannel { channel_id = 601 } },
            ],
            messages = [],
            users = [],
            chats = new Dictionary<long, ChatBase>
            {
                [41] = new Chat { id = 41, title = "Neighbours" },
                [42] = new Chat { id = 42, title = "Hikers", migrated_to = new InputChannel(601, 22), flags = Chat.Flags.deactivated | Chat.Flags.has_migrated_to },
                [601] = new Channel { id = 601, access_hash = 22, title = "Hikers", participants_count = supergroupMembers, flags = Channel.Flags.megagroup },
            },
        };

        // Act
        var dto = dialogs.ToDto();

        // Assert
        string[] expected = expectedFormerId is null ? expectedIds.Split(',') : ["41", expectedIds];
        dto.Chats.Select(chat => chat.Id).Should().Equal(expected);
        dto.Chats.Last().FormerId.Should().Be(expectedFormerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToDto_MessagesDialogs_EqualIdsOfDifferentPeerKinds_KeepTheirOwnTopMessage(bool reverseMessages)
    {
        // Arrange — users, chats and channels number their ids independently, so each id here belongs to two peers.
        var baseDate = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        Message[] messages =
        [
            new() { id = 4201, date = baseDate, peer_id = new PeerUser { user_id = 42 } },
            new() { id = 4202, date = baseDate.AddDays(1), peer_id = new PeerChat { chat_id = 42 } },
            new() { id = 4301, date = baseDate.AddDays(2), peer_id = new PeerUser { user_id = 43 } },
            new() { id = 4302, date = baseDate.AddDays(3), peer_id = new PeerChannel { channel_id = 43 } },
            new() { id = 4401, date = baseDate.AddDays(4), peer_id = new PeerUser { user_id = 44 } },
            new() { id = 4402, date = baseDate.AddDays(5), peer_id = new PeerChannel { channel_id = 44 } },
        ];
        var dialogs = new Messages_Dialogs
        {
            dialogs =
            [
                new Dialog { peer = new PeerUser { user_id = 42 } },
                new Dialog { peer = new PeerChat { chat_id = 42 } },
                new Dialog { peer = new PeerUser { user_id = 43 } },
                new Dialog { peer = new PeerChannel { channel_id = 43 } },
                new Dialog { peer = new PeerUser { user_id = 44 } },
                new Dialog { peer = new PeerChannel { channel_id = 44 } },
            ],
            messages = reverseMessages ? [.. Enumerable.Reverse(messages)] : messages,
            users = new Dictionary<long, User>
            {
                [42] = new() { id = 42, first_name = "User 42" },
                [43] = new() { id = 43, first_name = "User 43" },
                [44] = new() { id = 44, first_name = "User 44" },
            },
            chats = new Dictionary<long, ChatBase>
            {
                [42] = new Chat { id = 42, title = "Group 42" },
                [43] = new Channel { id = 43, access_hash = 11, title = "Channel 43", flags = Channel.Flags.broadcast },
                [44] = new Channel { id = 44, access_hash = 22, title = "Supergroup 44", participants_count = 5, flags = Channel.Flags.megagroup },
            },
        };

        // Act
        var dto = dialogs.ToDto();

        // Assert
        DtoDialog DialogWith(string userId) => dto.Dialogs.Single(dialog => dialog.Recipient!.Id.ToString() == userId);

        DialogWith("42").LastMessageId.Should().Be("4201");
        DialogWith("42").LastMessageDate.Should().Be(baseDate);
        DialogWith("43").LastMessageId.Should().Be("4301");
        DialogWith("43").LastMessageDate.Should().Be(baseDate.AddDays(2));
        DialogWith("44").LastMessageId.Should().Be("4401");
        DialogWith("44").LastMessageDate.Should().Be(baseDate.AddDays(4));
        dto.Chats.Select(chat => (chat.Id, chat.LastMessageDate)).Should().Equal(("42", baseDate.AddDays(1)), ("44", baseDate.AddDays(5)));
        dto.Channels.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Id = "43",
            LastMessageId = "4302",
            LastMessageDate = (DateTime?)baseDate.AddDays(3),
        });
    }

    [Fact]
    public void ToDto_MessagesDialogs_ForbiddenChannel_IsSkipped()
    {
        // Arrange
        var dialogs = new Messages_Dialogs
        {
            dialogs = [new Dialog { peer = new PeerChannel { channel_id = 700 } }],
            messages = [],
            users = [],
            chats = new Dictionary<long, ChatBase> { [700] = new ChannelForbidden { id = 700, title = "Banned" } },
        };

        // Act
        var dto = dialogs.ToDto();

        // Assert
        dto.Channels.Should().BeEmpty();
    }
}
