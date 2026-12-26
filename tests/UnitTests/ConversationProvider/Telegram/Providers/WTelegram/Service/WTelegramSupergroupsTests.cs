using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using TL;
using TL.Methods;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramSupergroupsTests
{
    private const long SupergroupId = 9_000;
    private const long OldChatId = 42;
    private const int OldMessages = 350;

    private static readonly InputPeerChannel Supergroup = new(SupergroupId, 1);

    [Fact]
    public async Task OldChatOfAsync_SupergroupThatNamesIt_IsTheChatNamed()
    {
        // Arrange
        await using var client = Telegram(namedBySupergroup: OldChatId);
        var supergroups = new WTelegramSupergroups(client, new WTelegramPeerCache());

        // Act
        var oldChat = await supergroups.OldChatOfAsync(Supergroup);

        // Assert
        oldChat.Should().BeEquivalentTo(new { Id = OldChatId, MessagesCount = OldMessages });
    }

    [Fact]
    public async Task OldChatOfAsync_OnlyTheChatNamesTheSupergroup_IsThatChat_OnceTheListHasCome()
    {
        // Arrange
        await using var client = Telegram(namedBySupergroup: 0);
        var peers = new WTelegramPeerCache();
        var supergroups = new WTelegramSupergroups(client, peers);

        // Act
        var beforeTheList = await supergroups.OldChatOfAsync(Supergroup);
        peers.Remember(new Messages_Dialogs
        {
            users = [],
            chats = new Dictionary<long, ChatBase>
            {
                [41] = new Chat { id = 41, title = "Climbers", migrated_to = new InputChannel(8_000, 1) },
                [OldChatId] = new Chat { id = OldChatId, title = "Hikers", migrated_to = new InputChannel(SupergroupId, 1) },
                [SupergroupId] = new Channel { id = SupergroupId, title = "Hikers" },
            },
        });
        var afterTheList = await supergroups.OldChatOfAsync(Supergroup);

        // Assert
        beforeTheList.Should().BeNull();
        afterTheList.Should().BeEquivalentTo(new { Id = OldChatId, MessagesCount = OldMessages });
        client.Asked.Should().Equal(nameof(Channels_GetFullChannel), nameof(Messages_GetHistory));
    }

    private static OfflineTelegramClient Telegram(long namedBySupergroup) => new(query => query switch
    {
        Channels_GetFullChannel => new Messages_ChatFull
        {
            full_chat = new ChannelFull { id = SupergroupId, migrated_from_chat_id = namedBySupergroup },
            chats = [],
            users = [],
        },
        Messages_GetHistory { peer: InputPeerChat { chat_id: OldChatId } } =>
            new Messages_MessagesSlice { count = OldMessages, messages = [], chats = [], users = [] },
        _ => new RpcException(400, "NOT_EXPECTED"),
    });
}
