using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Exceptions;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation;

public class DataTransformationManagerTests
{
    [Fact]
    public void TransformToBytes_CallsPipelineInSerializeCompressEncryptMetadataOrder()
    {
        // Arrange
        var log = new List<string>();
        var serialization = new RecordingSerializationService(log, [1], new DtoUser());
        var compression = new RecordingCompressionService(log, compressed: [2], decompressed: []);
        var encryption = new RecordingEncryptionService(log, encrypted: [3], decrypted: []);
        var metadata = new RecordingMetadataService(log, serializedContainer: [4], deserializedContainer: new() { Type = typeof(DtoUser), Bytes = [] });
        var manager = CreateManager(serialization, compression, encryption, metadata, version: 5);
        var record = new DtoUser { Id = "42", FirstName = "Ada" };

        // Act
        var result = manager.TransformToBytes(record);

        // Assert
        result.Should().Equal(4);
        log.Should().Equal("Serialize", "Compress", "Encrypt", "SerializeMetadata");
        metadata.SerializedContainer.Should().BeEquivalentTo(new
        {
            Version = 5,
            Type = typeof(DtoUser),
            Bytes = new byte[] { 3 },
        });
    }

    [Fact]
    public void TransformFromBytes_CallsPipelineInMetadataDecryptDecompressDeserializeOrder()
    {
        // Arrange
        var log = new List<string>();
        var expected = new DtoUser { Id = "99", FirstName = "Grace" };
        var serialization = new RecordingSerializationService(log, [], expected);
        var compression = new RecordingCompressionService(log, compressed: [], decompressed: [2]);
        var encryption = new RecordingEncryptionService(log, encrypted: [], decrypted: [1]);
        var metadata = new RecordingMetadataService(log, serializedContainer: [], deserializedContainer: new DtoMetadataContainer
        {
            Version = 5,
            Type = typeof(DtoUser),
            Bytes = [0],
        });
        var manager = CreateManager(serialization, compression, encryption, metadata, version: 5);

        // Act
        var result = manager.TransformFromBytes([9]);

        // Assert
        result.Should().BeSameAs(expected);
        log.Should().Equal("DeserializeMetadata", "Decrypt", "Decompress", "Deserialize");
        serialization.DeserializedType.Should().Be(typeof(DtoUser));
    }

    [Fact]
    public void TransformFromBytes_WhenMetadataVersionDoesNotMatch_ThrowsVersionMismatchExceptionBeforeDecrypting()
    {
        // Arrange
        var log = new List<string>();
        var manager = CreateManager(
            new RecordingSerializationService(log, [], new DtoUser()),
            new RecordingCompressionService(log, [], []),
            new RecordingEncryptionService(log, [], []),
            new RecordingMetadataService(log, [], new DtoMetadataContainer
            {
                Version = 4,
                Type = typeof(DtoUser),
                Bytes = [0],
            }),
            version: 5);

        // Act
        var act = () => manager.TransformFromBytes([9]);

        // Assert
        act.Should().Throw<VersionMismatchException>();
        log.Should().Equal("DeserializeMetadata");
    }
    [Fact]
    public void TransformFromBytes_WhenMetadataBytesAreInvalid_ThrowsBeforeDecrypting()
    {
        // Arrange
        var log = new List<string>();
        var manager = CreateManager(
            new RecordingSerializationService(log, [], new DtoUser()),
            new RecordingCompressionService(log, [], []),
            new RecordingEncryptionService(log, [], []),
            new ThrowingMetadataService(log, new FormatException("invalid metadata")),
            version: 5);

        // Act
        var act = () => manager.TransformFromBytes([9]);

        // Assert
        act.Should().Throw<FormatException>();
        log.Should().Equal("DeserializeMetadata");
    }

    [Fact]
    public void TransformToBytesAndFromBytes_WithRealNoEncryptionPipeline_RoundTripsAllowedDtoType()
    {
        // Arrange
        var manager = TestCaches.TransformationManager(version: 3);
        var record = new DtoUser
        {
            Id = "user-1",
            FirstName = "Test",
            LastName = "User",
            UserName = "test_user",
        };

        // Act
        var bytes = manager.TransformToBytes(record);
        var restored = manager.TransformFromBytes(bytes);

        // Assert
        restored.Should().BeEquivalentTo(record, options => options.Excluding(user => user.Photo));
    }

    private static DataTransformationManager CreateManager(
        ISerializationService serializationService,
        ICompressionService compressionService,
        IEncryptionService encryptionService,
        IMetadataService metadataService,
        int version) =>
        new(serializationService, compressionService, encryptionService, metadataService, TestCaches.Settings(version));

    private sealed class RecordingSerializationService(List<string> log, byte[] serialized, object deserialized)
        : ISerializationService
    {
        public Type? DeserializedType { get; private set; }

        public byte[] Serialize<T>(T record)
        {
            log.Add("Serialize");
            return serialized;
        }

        public object Deserialize(byte[] data, Type type)
        {
            log.Add("Deserialize");
            DeserializedType = type;
            return deserialized;
        }
    }

    private sealed class RecordingCompressionService(List<string> log, byte[] compressed, byte[] decompressed)
        : ICompressionService
    {
        public byte[] Compress(byte[] originalBytes)
        {
            log.Add("Compress");
            return compressed;
        }

        public byte[] Decompress(byte[] originalBytes)
        {
            log.Add("Decompress");
            return decompressed;
        }
    }

    private sealed class RecordingEncryptionService(List<string> log, byte[] encrypted, byte[] decrypted)
        : IEncryptionService
    {
        public byte[] Encrypt(byte[] plainBytes)
        {
            log.Add("Encrypt");
            return encrypted;
        }

        public byte[] Decrypt(byte[] encryptedBytes)
        {
            log.Add("Decrypt");
            return decrypted;
        }
    }
    private sealed class ThrowingMetadataService(List<string> log, Exception exception) : IMetadataService
    {
        public byte[] SerializeMetadataContainer(DtoMetadataContainer metadata) =>
            throw new NotSupportedException();

        public DtoMetadataContainer DeserializeMetadataContainer(byte[] containerBytes)
        {
            log.Add("DeserializeMetadata");
            throw exception;
        }
    }

    private sealed class RecordingMetadataService(
        List<string> log,
        byte[] serializedContainer,
        DtoMetadataContainer deserializedContainer)
        : IMetadataService
    {
        public DtoMetadataContainer? SerializedContainer { get; private set; }

        public byte[] SerializeMetadataContainer(DtoMetadataContainer metadata)
        {
            log.Add("SerializeMetadata");
            SerializedContainer = metadata;
            return serializedContainer;
        }

        public DtoMetadataContainer DeserializeMetadataContainer(byte[] containerBytes)
        {
            log.Add("DeserializeMetadata");
            return deserializedContainer;
        }
    }
}
