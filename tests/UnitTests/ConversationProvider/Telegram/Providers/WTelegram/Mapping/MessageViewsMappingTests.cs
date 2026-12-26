using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class MessageViewsMappingTests
{
    [Fact]
    public void Map_AlignsResultsToRequestedIdsByIndex_AndReadsFlaggedCounters()
    {
        // Arrange
        var views = new[]
        {
            new MessageViews { flags = MessageViews.Flags.has_views | MessageViews.Flags.has_forwards, views = 100, forwards = 5 },
            new MessageViews
            {
                flags = MessageViews.Flags.has_views | MessageViews.Flags.has_replies,
                views = 200,
                replies = new MessageReplies { flags = MessageReplies.Flags.comments, replies = 9 },
            },
        };

        // Act
        var result = MessageViewsMapping.Map(["10", "11"], views);

        // Assert
        result.Should().Equal(
            new DtoMessageCounters("10", 100, 5, null),
            new DtoMessageCounters("11", 200, null, 9));
    }

    [Fact]
    public void Map_MissingFlags_YieldNullSoCachedValuesAreLeftUntouched()
    {
        // Arrange
        var views = new[] { new MessageViews { views = 999, forwards = 999 } };

        // Act
        var result = MessageViewsMapping.Map(["10"], views);

        // Assert
        result.Should().ContainSingle().Which.Should().Be(new DtoMessageCounters("10", null, null, null));
    }

    [Fact]
    public void Map_RepliesWithoutCommentSection_LeavesCommentCountNull()
    {
        // A reply thread that is not a channel comment section (no `comments` flag) is not a comment count.

        // Arrange
        var views = new[]
        {
            new MessageViews
            {
                flags = MessageViews.Flags.has_views | MessageViews.Flags.has_replies,
                views = 50,
                replies = new MessageReplies { replies = 3 },
            },
        };

        // Act
        var result = MessageViewsMapping.Map(["10"], views);

        // Assert
        result[0].Views.Should().Be(50);
        result[0].CommentsCount.Should().BeNull();
    }

    [Fact]
    public void Map_NullInputs_ReturnEmpty()
    {
        // Act & Assert
        MessageViewsMapping.Map(null!, []).Should().BeEmpty();
        MessageViewsMapping.Map(["1"], null!).Should().BeEmpty();
    }

    [Fact]
    public void Map_FewerResultsThanRequested_MapsOnlyWhatReturned_InRequestOrder()
    {
        // Arrange
        var views = new[] { new MessageViews { flags = MessageViews.Flags.has_views, views = 7 } };

        // Act
        var result = MessageViewsMapping.Map(["10", "11"], views);

        // Assert
        result.Should().ContainSingle().Which.MessageId.Should().Be("10");
    }
}
