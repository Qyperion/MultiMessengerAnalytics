using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class MessageContainerMappingExtensionsTests
{
    [Fact]
    public void ToDto_MessagesMessages_FiltersNullMessagesAndUsesArrayLengthAsCount()
    {
        // Arrange
        var messages = new Messages_Messages
        {
            messages =
            [
                new Message { id = 1, peer_id = new PeerUser { user_id = 2 } },
                new MessageEmpty { id = 2 },
            ]
        };

        // Act
        var dto = messages.ToDto();

        // Assert
        dto.Count.Should().Be(2);
        dto.Messages.Should().ContainSingle(m => m.MessageId == "1");
    }

    [Fact]
    public void ToDto_MessagesSlice_UsesSliceCount()
    {
        // Arrange
        var messages = new Messages_MessagesSlice
        {
            count = 9,
            messages = [new Message { id = 1, peer_id = new PeerUser { user_id = 2 } }]
        };

        // Act
        var dto = messages.ToDto();

        // Assert
        dto.Count.Should().Be(9);
        dto.Messages.Should().ContainSingle();
    }

    [Fact]
    public void ToDto_ChannelMessages_UsesTheChannelsCount()
    {
        // Arrange
        var messages = new Messages_ChannelMessages
        {
            count = 900,
            messages = [new Message { id = 1, peer_id = new PeerChannel { channel_id = 800 } }],
        };

        // Act
        var dto = messages.ToDto();

        // Assert
        dto.Count.Should().Be(900);
        dto.Messages.Should().ContainSingle();
    }

    [Fact]
    public void ToDto_AnswerWithoutMessages_IsEmpty()
    {
        // Act
        var dto = new Messages_MessagesNotModified { count = 9 }.ToDto();

        // Assert
        dto.Count.Should().Be(0);
        dto.Messages.Should().BeEmpty();
    }

    [Fact]
    public void ToDto_MessagesContainer_ResolvesForwardSourceNamesFromResponseUsers()
    {
        // Arrange — the users dictionary rides alongside the messages in the same response.
        var messages = new Messages_Messages
        {
            messages =
            [
                new Message
                {
                    id = 1,
                    peer_id = new PeerUser { user_id = 2 },
                    fwd_from = new MessageFwdHeader { from_id = new PeerUser { user_id = 42 } },
                },
            ],
            users = new Dictionary<long, User> { [42] = new() { id = 42, first_name = "Ada" } },
            chats = [],
        };

        // Act
        var dto = messages.ToDto();

        // Assert
        dto.Messages.Should().ContainSingle().Which.ForwardInfo!.SourceName.Should().Be("Ada");
    }
}
