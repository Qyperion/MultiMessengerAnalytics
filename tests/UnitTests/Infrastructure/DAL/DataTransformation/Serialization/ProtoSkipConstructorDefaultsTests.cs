using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Serialization;

// SkipConstructor means initializers never run: an absent field lands as null despite the non-nullable annotation,
// a written one (even empty) survives. A new non-nullable property on a cached DTO needs a schema-version bump.
public class ProtoSkipConstructorDefaultsTests
{
    private readonly ProtoBufSerializationService _serializer = new();

    private T RoundTrip<T>(T value) => (T)_serializer.Deserialize(_serializer.Serialize(value), typeof(T));

    [Fact]
    public void WrittenStrings_SurviveTheRoundTrip_IncludingEmptyOnes()
    {
        // Arrange & Act
        var restored = RoundTrip(new DtoForwardInfo
        {
            SourceUserId = string.Empty,
            SourceName = "Ada",
            OriginalDate = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
        });

        // Assert
        restored.SourceUserId.Should().BeEmpty();
        restored.SourceName.Should().Be("Ada");
    }

    [Fact]
    public void AbsentString_DeserializesToNull_DespiteTheNonNullableAnnotation()
    {
        // Writing null omits the field.

        // Arrange & Act
        var restored = RoundTrip(new DtoForwardInfo { SourceUserId = null!, SourceName = null! });

        // Assert
        restored.SourceUserId.Should().BeNull();
        restored.SourceName.Should().BeNull();
    }

    [Fact]
    public void AbsentNestedMessageMembers_DeserializeToNull()
    {
        // Arrange & Act
        var restored = RoundTrip(new DtoMessage
        {
            MessageId = null!,
            Media = null!,
            Call = null!,
            Entities = null,
        });

        // Assert
        restored.MessageId.Should().BeNull();
        restored.Media.Should().BeNull();
        restored.Call.Should().BeNull();
        restored.Entities.Should().BeNull();
    }

    [Fact]
    public void MessagesWithoutAnId_AreEqual_AndHashAlike()
    {
        // Arrange
        var first = RoundTrip(new DtoMessage { MessageId = null! });
        var second = RoundTrip(new DtoMessage { MessageId = null! });

        // Act
        var distinct = new HashSet<DtoMessage> { first, second };

        // Assert
        first.Should().Be(second);
        first.GetHashCode().Should().Be(second.GetHashCode());
        distinct.Should().ContainSingle();
    }

    [Fact]
    public void MessagesWithAnId_HashByItsOrdinalValue()
    {
        // Arrange & Act
        var restored = RoundTrip(new DtoMessage { MessageId = "42" });

        // Assert
        restored.GetHashCode().Should().Be(StringComparer.Ordinal.GetHashCode("42"));
        restored.Should().NotBe(new DtoMessage { MessageId = "43" });
    }

    [Fact]
    public void AbsentDialogId_DeserializesToNull_WhichIsWhyCallersGuardIt()
    {
        // Arrange & Act
        var restored = RoundTrip(new DtoDialog { Id = null! });

        // Assert
        restored.Id.Should().BeNull();
    }

    [Fact]
    public void StaleManifestVersion_SurvivesDeserialization_SoTheReaderCanRejectIt()
    {
        // The version gate is the defence against the absent-field hole: the reader discards another schema's entry.

        // Arrange & Act
        var restored = RoundTrip(new CachedMessagesManifest { SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion + 1, ChunkCount = 7 });

        // Assert
        restored.SchemaVersion.Should().Be(CachedMessagesManifest.CurrentSchemaVersion + 1);
    }
}
