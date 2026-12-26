using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using TL;
using TL.Methods;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramApiClientTests
{
    private const long OwnerId = 42;
    private const long SupergroupId = 9_000;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetUserInfo_OfTheAccount_AsksAboutItself()
    {
        // Arrange
        InputUserBase? asked = null;
        await using var client = new OfflineTelegramClient(query =>
        {
            asked = (query as Users_GetFullUser)?.id;
            return FullUser(new User { id = OwnerId, first_name = "Ada" });
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var user = await apiClient.GetUserInfo(Cancellation);

        // Assert
        user!.Id.Id.Should().Be("42");
        user.FirstName.Should().Be("Ada");
        asked.Should().BeOfType<InputUserSelf>();
    }

    [Fact]
    public async Task GetUserInfo_OfAnotherPerson_AsksWithTheirAccessHash()
    {
        // Arrange
        InputUserBase? asked = null;
        await using var client = new OfflineTelegramClient(query =>
        {
            asked = (query as Users_GetFullUser)?.id;
            return FullUser(new User { id = 5, first_name = "Olive" });
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var user = await apiClient.GetUserInfo(userId: 5, accessHash: 50, Cancellation);

        // Assert
        user!.FirstName.Should().Be("Olive");
        asked.Should().BeEquivalentTo(new InputUser(5, 50));
    }

    [Fact]
    public async Task GetUserInfo_TelegramSendsNoPerson_IsNoOne()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(_ => FullUser());
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var account = await apiClient.GetUserInfo(Cancellation);
        var other = await apiClient.GetUserInfo(userId: 5, accessHash: 50, Cancellation);

        // Assert
        account.Should().BeNull();
        other.Should().BeNull();
    }

    [Fact]
    public async Task GetUserConversations_AsksTheSizeOnlyOfASupergroupListedWithoutOne()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(query => query switch
        {
            Messages_GetDialogs => new Messages_Dialogs
            {
                dialogs = [DialogOf(SupergroupId), DialogOf(9_001), DialogOf(800)],
                messages = [],
                users = [],
                chats = new Dictionary<long, ChatBase>
                {
                    [SupergroupId] = new Channel { id = SupergroupId, title = "Hikers", flags = Channel.Flags.megagroup },
                    [9_001] = new Channel { id = 9_001, title = "Climbers", flags = Channel.Flags.megagroup, participants_count = 12 },
                    [800] = new Channel { id = 800, title = "Trail news", flags = Channel.Flags.broadcast },
                },
            },
            Channels_GetFullChannel => new Messages_ChatFull
            {
                full_chat = new ChannelFull { id = SupergroupId, participants_count = 8 },
                chats = [],
                users = [],
            },
            _ => new RpcException(400, "NOT_EXPECTED"),
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var conversations = await apiClient.GetUserConversations(Cancellation);

        // Assert
        conversations.Chats.Select(chat => (chat.Title, chat.MembersCount)).Should().BeEquivalentTo([("Hikers", 8), ("Climbers", 12)]);
        client.Asked.Should().Equal(nameof(Messages_GetDialogs), nameof(Channels_GetFullChannel));
    }

    [Fact]
    public async Task GetChatRoster_OfAGroup_TellsItsPeopleAndWhoInvitedThem()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(_ => new Messages_ChatFull
        {
            full_chat = new ChatFull
            {
                id = 7,
                participants = new ChatParticipants
                {
                    participants = [new ChatParticipantCreator { user_id = OwnerId }, new ChatParticipant { user_id = 5, inviter_id = OwnerId }],
                },
            },
            chats = [],
            users = People(),
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var roster = await apiClient.GetChatRoster(new DtoInputPeer { Id = "7", PeerType = DtoInputPeerType.Chat }, Cancellation);

        // Assert
        roster.Users.Select(user => user.FirstName).Should().BeEquivalentTo("Ada", "Olive");
        roster.Participants.Select(participant => (participant.UserId, participant.InviterUserId)).Should().Equal(("42", null), ("5", "42"));
    }

    [Fact]
    public async Task GetChatRoster_OfASupergroup_TellsItsPeople()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(query => query is Channels_GetParticipants
            ? new Channels_ChannelParticipants
            {
                participants = [new ChannelParticipantCreator { user_id = OwnerId }, new ChannelParticipant { user_id = 5 }],
                chats = [],
                users = People(),
            }
            : new RpcException(400, "NOT_EXPECTED"));
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var roster = await apiClient.GetChatRoster(Supergroup, Cancellation);

        // Assert
        roster.Users.Select(user => user.FirstName).Should().BeEquivalentTo("Ada", "Olive");
        roster.Participants.Select(participant => participant.UserId).Should().Equal("42", "5");
    }

    [Fact]
    public async Task GetChatRoster_OfASupergroupThatHidesItsMembers_IsEmpty()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(_ => new RpcException(400, "CHAT_ADMIN_REQUIRED"));
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var roster = await apiClient.GetChatRoster(Supergroup, Cancellation);

        // Assert
        roster.Users.Should().BeEmpty();
        roster.Participants.Should().BeEmpty();
    }

    [Fact]
    public async Task GetChatRoster_OfAPerson_IsAMistakeOfTheCaller()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(_ => new RpcException(400, "NOT_EXPECTED"));
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var act = () => apiClient.GetChatRoster(new DtoInputPeer { Id = "5", PeerType = DtoInputPeerType.User }, Cancellation);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
        client.Asked.Should().BeEmpty();
    }

    private static DtoInputPeer Supergroup => new() { Id = "9000", AccessHash = "1", PeerType = DtoInputPeerType.Supergroup };

    private static Dialog DialogOf(long channelId) => new() { peer = new PeerChannel { channel_id = channelId } };

    private static Dictionary<long, User> People() => new()
    {
        [OwnerId] = new User { id = OwnerId, first_name = "Ada" },
        [5] = new User { id = 5, first_name = "Olive" },
    };

    private static Users_UserFull FullUser(params User[] users) => new()
    {
        full_user = new UserFull { id = users.FirstOrDefault()?.id ?? 0 },
        users = users.ToDictionary(user => user.id),
        chats = [],
    };
}
