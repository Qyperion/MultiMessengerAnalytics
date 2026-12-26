using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Serialization;

public class ReactionIdentitySerializationTests
{
    private readonly ProtoBufSerializationService _serializer = new();

    [Fact]
    public void EmptyReactorList_EmitsNoFieldAndDeserializesWithoutData()
    {
        // Arrange — an empty repeated field serializes to zero bytes.
        var reaction = new DtoReaction { Emoji = "👍", Count = 2 };

        // Act
        var restored = RoundTrip(reaction);

        // Assert
        restored.Emoji.Should().Be("👍");
        restored.Count.Should().Be(2);
        restored.ReactorUserIds.Should().BeNullOrEmpty();
    }

    [Fact]
    public void MessageChunk_RoundTrip_PreservesReactorIdentitiesAndFetchedMarker()
    {
        // Arrange
        var chunk = new[]
        {
            new DtoMessage
            {
                MessageId = "1",
                Reactions =
                [
                    new DtoReaction { Emoji = "👍", Count = 2, ReactorUserIds = ["7", "8"] },
                    new DtoReaction { Emoji = "555", Count = 1, IsCustomEmoji = true, ReactorUserIds = ["9"] },
                ],
                ReactorsFetched = true,
            },
        };

        // Act
        var bytes = _serializer.Serialize(chunk);
        var restored = (DtoMessage[])_serializer.Deserialize(bytes, typeof(DtoMessage[]));

        // Assert
        var message = restored.Should().ContainSingle().Which;
        message.ReactorsFetched.Should().BeTrue();
        message.Reactions.Should().HaveCount(2);
        message.Reactions[0].ReactorUserIds.Should().Equal("7", "8");
        message.Reactions[1].ReactorUserIds.Should().Equal("9");
        message.Reactions[1].IsCustomEmoji.Should().BeTrue();
    }

    [Fact]
    public void MessageWithoutReactorData_RoundTrips_WithUnfetchedMarker()
    {
        // Arrange
        var chunk = new[]
        {
            new DtoMessage
            {
                MessageId = "1",
                Reactions = [new DtoReaction { Emoji = "👍", Count = 4 }],
            },
        };

        // Act
        var bytes = _serializer.Serialize(chunk);
        var restored = (DtoMessage[])_serializer.Deserialize(bytes, typeof(DtoMessage[]));

        // Assert
        var message = restored.Should().ContainSingle().Which;
        message.ReactorsFetched.Should().BeFalse();
        message.Reactions.Should().ContainSingle().Which.ReactorUserIds.Should().BeNullOrEmpty();
    }

    private DtoReaction RoundTrip(DtoReaction reaction)
    {
        var bytes = _serializer.Serialize(reaction);
        return (DtoReaction)_serializer.Deserialize(bytes, typeof(DtoReaction));
    }
}
