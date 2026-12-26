using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Exceptions;
using MultiMessengerAnalytics.Infrastructure.DAL.Extensions;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Versioning;

public class MetadataServiceTests
{
    [Theory]
    [MemberData(nameof(KeyedTypes))]
    public void SerializeAndDeserializeMetadataContainer_WithKeyedType_RoundTripsMetadata(Type type)
    {
        // Arrange
        var service = new MetadataService();
        byte[] payload = [1, 3, 5, 7];
        var container = new DtoMetadataContainer
        {
            Version = 17,
            Type = type,
            Bytes = payload,
        };

        // Act
        var serialized = service.SerializeMetadataContainer(container);
        var restored = service.DeserializeMetadataContainer(serialized);

        // Assert
        restored.Version.Should().Be(17);
        restored.Type.Should().Be(type);
        restored.Bytes.Should().Equal(payload);
    }

    [Fact]
    public void TypeKeys_StayTheOnesAlreadyStoredInCaches()
    {
        // Assert
        MetadataService.TypeKeys.Should().BeEquivalentTo(new Dictionary<Type, string>
        {
            [typeof(int)] = "int",
            [typeof(byte[])] = "bytes",
            [typeof(DtoMessage[])] = "messages",
            [typeof(DtoUser)] = "user",
            [typeof(DtoUserConversations)] = "user-conversations",
            [typeof(DtoUserPhoto)] = "user-photo",
            [typeof(CachedMessagesManifest)] = "messages-manifest",
            [typeof(ChannelCountersManifest)] = "channel-counters",
            [typeof(CachedChatSummary)] = "chat-summary",
            [typeof(CachedGlobalChatSelection)] = "global-chat-selection",
            [typeof(CachedEmptyChat)] = "empty-chat",
        });
    }

    [Fact]
    public void TypeKeys_AreUnique()
    {
        // Assert
        MetadataService.TypeKeys.Values.Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [MemberData(nameof(KeyedTypes))]
    public void SerializeMetadataContainer_WritesNeitherAssemblyNorVersionOfTheType(Type type)
    {
        // Arrange
        var service = new MetadataService();

        // Act
        var serialized = service.SerializeMetadataContainer(new DtoMetadataContainer { Version = 1, Type = type, Bytes = [] });

        // Assert
        var header = Encoding.UTF8.GetString(serialized[8..]);
        header.Should().NotContain("Version=")
            .And.NotContain("PublicKeyToken")
            .And.NotContain(type.Assembly.GetName().Name!)
            .And.NotContain(type.Namespace!);
    }

    [Fact]
    public void SerializeMetadataContainer_WritesVersionKeyLengthKeyAndPayloadInOrder()
    {
        // Arrange
        var service = new MetadataService();
        byte[] payload = [9, 8, 7];
        var keyBytes = Encoding.UTF8.GetBytes("int");

        // Act
        var serialized = service.SerializeMetadataContainer(new DtoMetadataContainer
        {
            Version = 2,
            Type = typeof(int),
            Bytes = payload,
        });

        // Assert
        serialized[..4].Should().Equal(BytesConvertExtensions.IntToBytes(2));
        serialized[4..8].Should().Equal(BytesConvertExtensions.IntToBytes(keyBytes.Length));
        serialized[8..(8 + keyBytes.Length)].Should().Equal(keyBytes);
        serialized[(8 + keyBytes.Length)..].Should().Equal(payload);
    }

    [Fact]
    public void SerializeMetadataContainer_WithTypeWithoutKey_Throws()
    {
        // Arrange
        var service = new MetadataService();

        // Act
        var act = () => service.SerializeMetadataContainer(new DtoMetadataContainer { Version = 1, Type = typeof(string), Bytes = [] });

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*System.String*");
    }

    [Fact]
    public void DeserializeMetadataContainer_WithUnknownTypeKey_ThrowsVersionMismatchException()
    {
        // Arrange
        var service = new MetadataService();
        var typeBytes = Encoding.UTF8.GetBytes("no-such-type");
        byte[] serialized =
        [
            .. BytesConvertExtensions.IntToBytes(1),
            .. BytesConvertExtensions.IntToBytes(typeBytes.Length),
            .. typeBytes,
            1,
        ];

        // Act
        var act = () => service.DeserializeMetadataContainer(serialized);

        // Assert
        act.Should().Throw<VersionMismatchException>()
            .WithMessage("Unknown cache metadata type*");
    }

    [Fact]
    public void SerializeAndDeserializeMetadataContainer_WithEmptyPayload_RoundTripsEmptyBytes()
    {
        // Arrange
        var service = new MetadataService();
        var container = new DtoMetadataContainer
        {
            Version = 3,
            Type = typeof(int),
            Bytes = [],
        };

        // Act
        var serialized = service.SerializeMetadataContainer(container);
        var restored = service.DeserializeMetadataContainer(serialized);

        // Assert
        restored.Version.Should().Be(3);
        restored.Type.Should().Be(typeof(int));
        restored.Bytes.Should().BeEmpty();
    }

    [Fact]
    public void DeserializeMetadataContainer_WithTruncatedMetadataBytes_ThrowsException()
    {
        // Arrange
        var service = new MetadataService();

        // Act
        var act = () => service.DeserializeMetadataContainer([1, 2, 3]);

        // Assert
        act.Should().Throw<Exception>();
    }

    [Fact]
    public void DeserializeMetadataContainer_WithTypeLengthBeyondBuffer_ThrowsException()
    {
        // Arrange
        var service = new MetadataService();
        byte[] serialized =
        [
            .. BytesConvertExtensions.IntToBytes(1),
            .. BytesConvertExtensions.IntToBytes(1024),
            .. Encoding.UTF8.GetBytes("int"),
        ];

        // Act
        var act = () => service.DeserializeMetadataContainer(serialized);

        // Assert
        act.Should().Throw<Exception>();
    }

    public static TheoryData<Type> KeyedTypes() => [.. MetadataService.TypeKeys.Keys];
}
