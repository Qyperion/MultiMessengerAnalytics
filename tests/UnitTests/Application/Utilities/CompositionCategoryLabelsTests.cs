using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class CompositionCategoryLabelsTests
{
    [Fact]
    public void ChannelPriority_LeavesOutCalls_AndKeepsEveryBucketASourceWithAllMediaAndForwardsCanFill()
    {
        // Act
        var buckets = CompositionCategoryLabels.ChannelPriority(MediaTypeSet.Attachments, tellsForwards: true);

        // Assert
        buckets.Should().Equal("voice/video", "media", "forwarded", "links", "emoji-only", "micro", "long", "normal text", "other");
    }

    [Fact]
    public void ChannelPriority_LeavesOutTheBucketsOfMediaAndForwardsTheSourceNeverHas()
    {
        // Act
        var buckets = CompositionCategoryLabels.ChannelPriority(MediaTypeSet.Of([MediaType.WebLink]), tellsForwards: false);

        // Assert
        buckets.Should().Equal("links", "emoji-only", "micro", "long", "normal text", "other");
    }

    [Fact]
    public void ChannelPriority_NamesVoiceAlone_ForASourceWithoutVideoMessages()
    {
        // Act
        var buckets = CompositionCategoryLabels.ChannelPriority(MediaTypeSet.Of([MediaType.VoiceMsg]), tellsForwards: true);

        // Assert
        buckets.Should().StartWith(["voice", "forwarded"]);
    }

    [Fact]
    public void ChatPriority_StartsWithCalls_AndEndsWithServiceLines()
    {
        // Act
        var buckets = CompositionCategoryLabels.ChatPriority(MediaTypeSet.Attachments, tellsCalls: true, tellsForwards: true);

        // Assert
        buckets.Should().Equal(
            "calls", "voice/video", "media", "forwarded", "links", "emoji-only", "micro", "long", "normal text", "service");
    }

    [Fact]
    public void ChatPriority_LeavesOutCalls_OfASourceThatTellsNone()
    {
        // Act
        var buckets = CompositionCategoryLabels.ChatPriority(MediaTypeSet.Attachments, tellsCalls: false, tellsForwards: true);

        // Assert
        buckets.Should().StartWith(["voice/video", "media", "forwarded"]).And.EndWith("service").And.NotContain("calls");
    }

    [Fact]
    public void ChatPriority_LeavesOutForwards_OfASourceThatTellsNone()
    {
        // Act
        var buckets = CompositionCategoryLabels.ChatPriority(MediaTypeSet.Attachments, tellsCalls: true, tellsForwards: false);

        // Assert
        buckets.Should().StartWith(["calls", "voice/video", "media", "links"]).And.NotContain("forwarded");
    }

    [Fact]
    public void ChatPriority_LeavesOutTheMediaBuckets_OfASourceWithoutMedia()
    {
        // Act
        var buckets = CompositionCategoryLabels.ChatPriority(MediaTypeSet.Of([MediaType.WebLink]), tellsCalls: true, tellsForwards: true);

        // Assert
        buckets.Should().StartWith(["calls", "forwarded", "links"]);
    }
}
