using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using System.Globalization;

using TL;
using TL.Methods;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramMessageReaderTests
{
    private const long SupergroupId = 9_000;
    private const long AuthorChannelId = 700;
    private const long DepartedMemberId = 5;
    private const long OldChatId = 42;

    // What Telegram Desktop takes from the ids of the old chat.
    private const int IdShift = 1_000_000_000;

    private static readonly DtoInputPeer Person = new() { Id = "6", AccessHash = "60", PeerType = DtoInputPeerType.User };
    private static readonly DtoInputPeer Supergroup = new() { Id = "9000", AccessHash = "1", PeerType = DtoInputPeerType.Supergroup };

    [Fact]
    public async Task GetMessageAuthors_ChannelWhoseMessagesCameFromTheCache_IsNamedByTheMessageReadAgain()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(Answer);
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var authors = await apiClient.GetMessageAuthors(
            new DtoInputPeer { Id = "9000", AccessHash = "1", PeerType = DtoInputPeerType.Supergroup },
            [new DtoMessageAuthor("700", "31"), new DtoMessageAuthor("5", "32")],
            TestContext.Current.CancellationToken);

        // Assert
        authors.Select(author => (author.Id, author.FirstName)).Should().Equal(("700", "Trail news"), ("5", "Olive"));
    }

    [Fact]
    public async Task GetMessageAuthors_OfAGroupThatIsNoSupergroup_ReadsNoMessage()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(Answer);
        using var apiClient = new WTelegramApiClient(client);

        // Act
        await apiClient.GetMessageAuthors(
            new DtoInputPeer { Id = "42", PeerType = DtoInputPeerType.Chat },
            [new DtoMessageAuthor("5", "32")],
            TestContext.Current.CancellationToken);

        // Assert
        client.Asked.Should().Equal(nameof(Users_GetUsers));
    }

    [Fact]
    public async Task GetHistoryPage_GivenUpWhileTheOldChatIsLookedUp_AsksForNoMessages()
    {
        // Arrange
        using var givingUp = new CancellationTokenSource();
        await using var client = new OfflineTelegramClient(query =>
        {
            givingUp.Cancel();
            return query is Channels_GetFullChannel
                ? new Messages_ChatFull { full_chat = new ChannelFull { id = SupergroupId }, chats = [], users = [] }
                : new RpcException(400, "NOT_EXPECTED");
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var page = () => apiClient.GetHistoryPage(
            new DtoInputPeer { Id = "9000", AccessHash = "1", PeerType = DtoInputPeerType.Supergroup },
            lastMessageId: null, offset: 0, minId: 0, givingUp.Token);

        // Assert
        await page.Should().ThrowAsync<OperationCanceledException>();
        client.Asked.Should().Equal(nameof(Channels_GetFullChannel));
    }

    [Fact]
    public async Task GetHistoryPage_AsksBelowTheLastMessage_SoThatOnesArrivingMeanwhileShiftNothing()
    {
        // Arrange
        Messages_GetHistory? asked = null;
        await using var client = new OfflineTelegramClient(query =>
        {
            asked = query as Messages_GetHistory;
            return History(count: 900, MessageOf(6, id: 98), new MessageEmpty { id = 97 }, MessageOf(6, id: 96));
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var page = await apiClient.GetHistoryPage(Person, lastMessageId: "100", offset: 2, minId: 50, TestContext.Current.CancellationToken);

        // Assert
        page.Select(message => message.MessageId).Should().Equal("98", "96");
        asked.Should().BeEquivalentTo(new { offset_id = 101, max_id = 101, add_offset = 2, min_id = 50, limit = ProviderLimits.MessagePageSize });
        asked!.peer.Should().BeEquivalentTo(new InputPeerUser(6, 60));
    }

    [Fact]
    public async Task GetHistoryPage_WithoutALastMessage_StartsFromTheNewest()
    {
        // Arrange
        Messages_GetHistory? asked = null;
        await using var client = new OfflineTelegramClient(query =>
        {
            asked = query as Messages_GetHistory;
            return History(count: 1, MessageOf(6, id: 98));
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        await apiClient.GetHistoryPage(Person, lastMessageId: null, offset: 0, minId: 0, TestContext.Current.CancellationToken);

        // Assert
        asked.Should().BeEquivalentTo(new { offset_id = 0, max_id = 0, add_offset = 0, min_id = 0 });
    }

    [Fact]
    public async Task GetHistoryPage_OfAnUpgradedGroup_GoesOnIntoTheOldChat()
    {
        // Arrange
        await using var client = UpgradedGroup(ownMessages: [MessageOf(5, id: 2)], oldMessages: [MessageOf(5, id: 350)]);
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var page = await apiClient.GetHistoryPage(Supergroup, lastMessageId: null, offset: 0, minId: 0, TestContext.Current.CancellationToken);

        // Assert
        page.Select(message => message.MessageId).Should().Equal("2", Shifted(350));
    }

    [Fact]
    public async Task GetLastMessageContainer_CountsTheWholeChat_AndGivesItsNewestMessage()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(_ => History(count: 900, MessageOf(6, id: 98)));
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var last = await apiClient.GetLastMessageContainer(Person, TestContext.Current.CancellationToken);

        // Assert
        last.Count.Should().Be(900);
        last.Messages.Should().ContainSingle().Which.MessageId.Should().Be("98");
    }

    [Theory]
    [InlineData(false, "2", 351)]
    [InlineData(true, null, 350)]
    public async Task GetLastMessageContainer_OfAnUpgradedGroup_CountsTheOldChatToo(bool isOwnHistoryCleared, string? newestOwnId, int count)
    {
        // Arrange
        await using var client = UpgradedGroup(
            ownMessages: isOwnHistoryCleared ? [] : [MessageOf(5, id: 2)], oldMessages: [MessageOf(5, id: 350)]);
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var last = await apiClient.GetLastMessageContainer(Supergroup, TestContext.Current.CancellationToken);

        // Assert
        last.Count.Should().Be(count);
        last.Messages.Should().ContainSingle().Which.MessageId.Should().Be(newestOwnId ?? Shifted(350));
    }

    [Fact]
    public async Task GetMessageReactors_ReadsPageAfterPage_UntilTelegramNamesNoNext()
    {
        // Arrange
        List<string?> offsets = [];
        await using var client = new OfflineTelegramClient(query =>
        {
            var offset = (query as Messages_GetMessageReactionsList)?.offset;
            offsets.Add(offset);
            return offset is null
                ? new Messages_MessageReactionsList { reactions = [ReactionOf(7)], chats = [], users = [], next_offset = "next" }
                : new Messages_MessageReactionsList { reactions = [ReactionOf(8)], chats = [], users = [] };
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var reactors = await apiClient.GetMessageReactors(Person, "31", TestContext.Current.CancellationToken);

        // Assert
        reactors.Select(reactor => reactor.UserId).Should().Equal("7", "8");
        offsets.Should().Equal(null, "next");
    }

    [Fact]
    public async Task GetMessageReactors_WhenTheOffsetNeverEnds_StopsAllTheSame()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(_ =>
            new Messages_MessageReactionsList { reactions = [ReactionOf(7)], chats = [], users = [], next_offset = "again" });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        await apiClient.GetMessageReactors(Person, "31", TestContext.Current.CancellationToken);

        // Assert
        client.Asked.Should().HaveCount(5);
    }

    [Fact]
    public async Task GetMessageReactors_OfAMessageFromBeforeTheUpgrade_AsksTheOldChatByItsOwnId()
    {
        // Arrange
        Messages_GetMessageReactionsList? asked = null;
        await using var client = UpgradedGroup(ownMessages: [], oldMessages: [], other: query =>
        {
            asked = query as Messages_GetMessageReactionsList;
            return new Messages_MessageReactionsList { reactions = [], chats = [], users = [] };
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var reactors = await apiClient.GetMessageReactors(Supergroup, Shifted(350), TestContext.Current.CancellationToken);

        // Assert
        reactors.Should().BeEmpty();
        asked.Should().BeEquivalentTo(new { id = 350 });
        asked!.peer.Should().BeEquivalentTo(new InputPeerChat(OldChatId));
    }

    [Fact]
    public async Task GetMessageReactors_OfAnIdThatIsNotTelegrams_AsksNothing()
    {
        // Arrange
        await using var client = new OfflineTelegramClient(Answer);
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var reactors = await apiClient.GetMessageReactors(Person, "not-a-number", TestContext.Current.CancellationToken);

        // Assert
        reactors.Should().BeEmpty();
        client.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task GetMessageCounters_LeavesOutIdsThatAreNotTelegrams_AndCountsNoViewOfItsOwn()
    {
        // Arrange
        Messages_GetMessagesViews? asked = null;
        await using var client = new OfflineTelegramClient(query =>
        {
            asked = query as Messages_GetMessagesViews;
            return new Messages_MessageViews { views = [ViewsOf(100), ViewsOf(300)], chats = [], users = [] };
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var counters = await apiClient.GetMessageCounters(
            new DtoInputPeer { Id = "800", AccessHash = "1", PeerType = DtoInputPeerType.Channel }, ["1", "draft", "3"],
            TestContext.Current.CancellationToken);

        // Assert
        counters.Select(counter => (counter.MessageId, counter.Views)).Should().Equal(("1", 100), ("3", 300));
        asked!.id.Should().Equal(1, 3);
        asked.increment.Should().BeFalse("opening a channel would inflate the counts it reports");
    }

    [Theory]
    [InlineData]
    [InlineData("draft")]
    public async Task GetMessageCounters_WithoutAnyIdOfTelegrams_AsksNothing(params string[] ids)
    {
        // Arrange
        await using var client = new OfflineTelegramClient(Answer);
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var counters = await apiClient.GetMessageCounters(Person, ids, TestContext.Current.CancellationToken);

        // Assert
        counters.Should().BeEmpty();
        client.Asked.Should().BeEmpty();
    }

    /// <summary>A supergroup that grew out of the group <see cref="OldChatId"/>.</summary>
    private static OfflineTelegramClient UpgradedGroup(Message[] ownMessages, Message[] oldMessages, Func<object, object>? other = null) =>
        new(query => query switch
        {
            Channels_GetFullChannel => new Messages_ChatFull
            {
                full_chat = new ChannelFull { id = SupergroupId, migrated_from_chat_id = OldChatId },
                chats = [],
                users = [],
            },
            Messages_GetHistory { peer: InputPeerChannel } => new Messages_ChannelMessages
            {
                count = ownMessages.Length,
                messages = ownMessages,
                chats = [],
                users = [],
            },
            Messages_GetHistory { peer: InputPeerChat { chat_id: OldChatId } } => History(count: 350, oldMessages),
            _ => other?.Invoke(query) ?? new RpcException(400, "NOT_EXPECTED"),
        });

    private static Messages_MessagesSlice History(int count, params MessageBase[] messages) =>
        new() { count = count, messages = messages, chats = [], users = [] };

    private static Message MessageOf(long userId, int id) =>
        new() { id = id, from_id = new PeerUser { user_id = userId }, peer_id = new PeerUser { user_id = userId }, message = "hello" };

    private static MessagePeerReaction ReactionOf(long userId) =>
        new() { peer_id = new PeerUser { user_id = userId }, reaction = new ReactionEmoji { emoticon = "👍" } };

    private static MessageViews ViewsOf(int views) => new() { views = views, flags = MessageViews.Flags.has_views };

    private static string Shifted(int oldId) => (oldId - IdShift).ToString(CultureInfo.InvariantCulture);

    private static object Answer(object query) => query switch
    {
        Channels_GetMessages => new Messages_ChannelMessages
        {
            messages =
            [
                new Message { id = 31, from_id = new PeerChannel { channel_id = AuthorChannelId }, peer_id = new PeerChannel { channel_id = SupergroupId } },
                new Message { id = 32, from_id = new PeerUser { user_id = DepartedMemberId }, peer_id = new PeerChannel { channel_id = SupergroupId } },
            ],
            chats = new Dictionary<long, ChatBase> { [AuthorChannelId] = new Channel { id = AuthorChannelId, title = "Trail news" } },
            users = [],
        },
        // Telegram turns down the whole request over one id that is no person's.
        Users_GetUsers { id: [InputUserFromMessage { user_id: DepartedMemberId }] } =>
            new UserBase[] { new User { id = DepartedMemberId, first_name = "Olive" } },
        _ => new RpcException(400, "USER_ID_INVALID"),
    };
}
