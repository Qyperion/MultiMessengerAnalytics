using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class ReactionListMappingTests
{
    [Fact]
    public void MapReactors_UserReaction_MapsIdAndEmoji()
    {
        // Arrange
        var reactions = new[]
        {
            new MessagePeerReaction { peer_id = new PeerUser { user_id = 7 }, reaction = new ReactionEmoji { emoticon = "👍" } },
        };

        // Act
        var result = ReactionListMapping.MapReactors(reactions);

        // Assert
        result.Should().ContainSingle();
        result[0].UserId.Should().Be("7");
        result[0].Emoji.Should().Be("👍");
        result[0].IsCustomEmoji.Should().BeFalse();
    }

    [Fact]
    public void MapReactors_CustomEmoji_UsesDocumentIdAndFlagsCustom()
    {
        // Arrange
        var reactions = new[]
        {
            new MessagePeerReaction { peer_id = new PeerUser { user_id = 5 }, reaction = new ReactionCustomEmoji { document_id = 555 } },
        };

        // Act
        var result = ReactionListMapping.MapReactors(reactions);

        // Assert
        result[0].Emoji.Should().Be("555");
        result[0].IsCustomEmoji.Should().BeTrue();
        result[0].UserId.Should().Be("5");
    }

    [Fact]
    public void MapReactors_NonUserPeer_IsSkippedAsUnattributable()
    {
        // Arrange — anonymous/channel reactions cannot be tied to a member, so they are dropped (partial knowledge).
        var reactions = new[]
        {
            new MessagePeerReaction { peer_id = new PeerUser { user_id = 7 }, reaction = new ReactionEmoji { emoticon = "👍" } },
            new MessagePeerReaction { peer_id = new PeerChannel { channel_id = 42 }, reaction = new ReactionEmoji { emoticon = "👍" } },
        };

        // Act
        var result = ReactionListMapping.MapReactors(reactions);

        // Assert
        result.Should().ContainSingle().Which.UserId.Should().Be("7");
    }

    [Fact]
    public void MapReactors_Null_ReturnsEmpty()
    {
        // Act
        var result = ReactionListMapping.MapReactors(null!);

        // Assert
        result.Should().BeEmpty();
    }
}
