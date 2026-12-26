using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.MessagesSearching.Seekers;

public class MediaMessagesSeekerTests
{
    [Fact]
    public void FilterMessages_MediaOnlyMessageWithEmptyText_PassesSizeFilter()
    {
        // Arrange
        var messages = new[]
        {
            new Message
            {
                MessageId = "a",
                FromId = "1",
                Date = DateTime.UtcNow,
                Text = string.Empty,
                Media = new Media { Type = MediaType.Photo, Size = 1000 },
            },
        };
        var seeker = new MediaMessagesSeeker(new MediaMessagesSearchOptions
        {
            MinMediaSize = 500,
            MaxMediaSize = 5000,
        });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("a");
    }

    [Theory]
    [InlineData(null, 5000L)]
    [InlineData(0L, null)]
    [InlineData(null, null)]
    public void FilterMessages_MediaWithoutASize_IsFoundOnlyWithoutALimit(long? min, long? max)
    {
        // Arrange
        Message[] messages =
        [
            new() { MessageId = "poll", FromId = "1", Media = new Media { Type = MediaType.Poll } },
            new() { MessageId = "photo", FromId = "1", Media = new Media { Type = MediaType.Photo, Size = 1000 } },
        ];
        var seeker = new MediaMessagesSeeker(new MediaMessagesSearchOptions { MinMediaSize = min, MaxMediaSize = max });

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        string[] expected = min is null && max is null ? ["poll", "photo"] : ["photo"];
        result.Select(found => found.Message.MessageId).Should().Equal(expected);
    }

    [Fact]
    public void FilterMessages_TextOnlyMessage_IsExcluded()
    {
        // Arrange
        var messages = new[]
        {
            new Message
            {
                MessageId = "text",
                FromId = "1",
                Date = DateTime.UtcNow,
                Text = "hello",
            },
            new Message
            {
                MessageId = "media",
                FromId = "1",
                Date = DateTime.UtcNow,
                Text = string.Empty,
                Media = new Media { Type = MediaType.Photo, Size = 1000 },
            },
        };
        var seeker = new MediaMessagesSeeker(new MediaMessagesSearchOptions());

        // Act
        var result = seeker.FilterMessages(messages);

        // Assert
        result.Should().ContainSingle().Which.Message.MessageId.Should().Be("media");
    }
}
