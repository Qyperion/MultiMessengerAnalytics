using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Serialization;

// The roster is not cached, but its DTOs carry protobuf contracts; these pin the wire shape for a future cache.
public class ChatRosterSerializationTests
{
    private readonly ProtoBufSerializationService _serializer = new();

    [Fact]
    public void Roster_RoundTrips_UsersAndParticipantMetadata()
    {
        // Arrange & Act
        var roster = new DtoChatRoster
        {
            Users =
            [
                new DtoUser { Id = "1", FirstName = "Ada", IsBot = false },
                new DtoUser { Id = "9", FirstName = "Botty", IsBot = true },
            ],
            Participants =
            [
                new DtoChatParticipant { UserId = "1", Rank = DtoChatParticipantRank.Creator },
                new DtoChatParticipant
                {
                    UserId = "9",
                    InviterUserId = "1",
                    JoinedDate = new DateTime(2026, 4, 2, 18, 30, 0, DateTimeKind.Utc),
                    Rank = DtoChatParticipantRank.Member,
                },
            ],
        };

        var bytes = _serializer.Serialize(roster);
        var restored = (DtoChatRoster)_serializer.Deserialize(bytes, typeof(DtoChatRoster));

        // Assert
        restored.Should().BeEquivalentTo(roster);
    }

    [Fact]
    public void EmptyRoster_RoundTrips_WithoutParticipants()
    {
        // SkipConstructor means empty collections come back absent rather than empty — consumers must tolerate both.

        // Arrange
        var bytes = _serializer.Serialize(new DtoChatRoster());

        // Act
        var restored = (DtoChatRoster)_serializer.Deserialize(bytes, typeof(DtoChatRoster));

        // Assert
        restored.Users.Should().BeNullOrEmpty();
        restored.Participants.Should().BeNullOrEmpty();
    }
}
