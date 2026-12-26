using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Serialization;

public class MessageEnrichmentSerializationTests
{
    private readonly ProtoBufSerializationService _serializer = new();

    [Fact]
    public void MessageWithDefaultEnrichment_RoundTrips_ToDefaults()
    {
        // Arrange — a message without any enrichment data.
        var chunk = new[]
        {
            new DtoMessage
            {
                MessageId = "1",
                FromId = "5",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "hello",
                Media = new DtoMedia { Type = DtoMediaType.Photo, Size = 42 },
                Call = new DtoCall(),
            },
        };

        // Act
        var bytes = _serializer.Serialize(chunk);
        var restored = (DtoMessage[])_serializer.Deserialize(bytes, typeof(DtoMessage[]));

        // Assert
        var message = restored.Should().ContainSingle().Which;
        message.ForwardInfo.Should().BeNull();
        message.Entities.Should().BeNullOrEmpty();
        message.ViaBotId.Should().BeNullOrEmpty();
        message.GroupedId.Should().BeNullOrEmpty();
        message.IsPinned.Should().BeFalse();
        message.Media.DurationSeconds.Should().Be(0);
        message.Media.StickerAltEmoji.Should().BeNullOrEmpty();
        message.Media.DiceEmoji.Should().BeNullOrEmpty();
        message.Media.DiceValue.Should().Be(0);
        message.Call.DiscardReason.Should().Be(DtoCallDiscardReason.None);
    }

    [Fact]
    public void MessageChunk_RoundTrip_PreservesEnrichmentFields()
    {
        // Arrange
        var chunk = new[]
        {
            new DtoMessage
            {
                MessageId = "1",
                FromId = "5",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "@ada look",
                Media = new DtoMedia
                {
                    Type = DtoMediaType.Gif,
                    Size = 2048,
                    DurationSeconds = 3.5,
                    FileName = "loop.mp4",
                    Url = "https://example.invalid",
                    StickerAltEmoji = "😀",
                    DiceEmoji = "🎲",
                    DiceValue = 6,
                },
                Call = new DtoCall { Type = DtoCallType.GroupCall, Duration = 300, DiscardReason = DtoCallDiscardReason.Hangup },
                ForwardInfo = new DtoForwardInfo
                {
                    SourceUserId = "42",
                    SourceName = "Ada Lovelace",
                    OriginalDate = new DateTime(2026, 5, 12, 8, 0, 0, DateTimeKind.Utc),
                },
                Entities =
                [
                    new DtoTextEntity { Type = DtoTextEntityType.MentionName, Offset = 0, Length = 4, UserId = "42" },
                    new DtoTextEntity { Type = DtoTextEntityType.TextUrl, Offset = 5, Length = 4, Url = "https://example.invalid/t" },
                ],
                ViaBotId = "99",
                GroupedId = "777",
                IsPinned = true,
            },
        };

        // Act
        var bytes = _serializer.Serialize(chunk);
        var restored = (DtoMessage[])_serializer.Deserialize(bytes, typeof(DtoMessage[]));

        // Assert
        var message = restored.Should().ContainSingle().Which;
        message.Media.Should().BeEquivalentTo(chunk[0].Media);
        message.Call.Should().BeEquivalentTo(chunk[0].Call);
        message.ForwardInfo.Should().BeEquivalentTo(chunk[0].ForwardInfo);
        message.Entities.Should().BeEquivalentTo(chunk[0].Entities);
        message.ViaBotId.Should().Be("99");
        message.GroupedId.Should().Be("777");
        message.IsPinned.Should().BeTrue();
    }
}
